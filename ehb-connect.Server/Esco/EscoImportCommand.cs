using System.Diagnostics;
using ehb_connect.Esco;
using ehb_connect.Server.Data;

namespace ehb_connect.Server.Esco
{
    /// <summary>
    /// <c>dotnet run --project ehb-connect.Server -- import-esco [options]</c>
    ///
    /// Admin-only by construction: a command-line mode, not an endpoint, so it adds nothing an
    /// attacker can reach. Whoever can run it already has the database connection string.
    /// It never runs on app startup (docs/features/skills-model-design.md).
    /// </summary>
    public static class EscoImportCommand
    {
        public const string Name = "import-esco";

        /// <summary>Warnings printed per run; a broken download could skip thousands of items.</summary>
        private const int MaxPrintedWarnings = 50;

        private const string Usage = """
            Usage: dotnet run --project ehb-connect.Server -- import-esco [options]

              --dry-run                  Download and compare, print the plan, write nothing.
              --no-database              Dry run against an empty catalogue (no database needed).
              --offline                  Use cached pages only; no network.
              --refresh                  Download every page again, overwriting the cache.
              --allow-mass-deactivation  Allow deactivating more than 5% of the active skills or occupations.
              --allow-mass-deletion      Allow deleting more than 5% of the rows of one link table
                                         (hierarchy, relations, labels, collections or occupation skills).
              --help                     Show this text.

            Settings: section "Esco" in appsettings.json (Version, CacheDirectory, ...).
            """;

        public static bool IsRequested(string[] args) =>
            args.Length > 0 && string.Equals(args[0], Name, StringComparison.OrdinalIgnoreCase);

        /// <returns>The process exit code: 0 done, 1 failed or blocked, 2 wrong arguments.</returns>
        public static async Task<int> RunAsync(IServiceProvider services, string[] args)
        {
            if (!TryParse(args.Skip(1), out var flags, out var error))
            {
                Console.Error.WriteLine(error);
                Console.Error.WriteLine(Usage);
                return 2;
            }
            if (flags.Help)
            {
                Console.WriteLine(Usage);
                return 0;
            }

            // Ctrl+C cancels cleanly; an unfinished transaction rolls back.
            using var cancel = new CancellationTokenSource();
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cancel.Cancel();
                Console.Error.WriteLine("Cancelling…");
            };

            try
            {
                return await RunAsync(services, flags, cancel.Token);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                Console.Error.WriteLine("Cancelled. Nothing was written.");
                return 1;
            }
            catch (Exception ex) when (ex is EscoApiException or EscoIncompleteDownloadException or EscoFormatException or ArgumentException)
            {
                Console.Error.WriteLine($"ESCO import failed: {ex.Message}");
                Console.Error.WriteLine("Nothing was written.");
                return 1;
            }
        }

        private static async Task<int> RunAsync(IServiceProvider services, Flags flags, CancellationToken cancellationToken)
        {
            var clock = Stopwatch.StartNew();
            void Log(string message) => Console.WriteLine($"[{clock.Elapsed:mm\\:ss}] {message}");

            var options = new EscoOptions();
            services.GetRequiredService<IConfiguration>().GetSection(EscoOptions.SectionName).Bind(options);
            options.Validate();

            var mode = flags.Offline ? EscoDownloadMode.Offline
                : flags.Refresh ? EscoDownloadMode.Refresh
                : EscoDownloadMode.CacheFirst;
            var cacheDirectory = options.ResolveCacheDirectory();
            Log($"ESCO {options.Version}, cache {cacheDirectory}, mode {mode}{(flags.DryRun ? ", dry run" : "")}");

            // 1. Download (or read from the cache) and check completeness.
            using var http = EscoApiClient.CreateHttpClient(options);
            using var api = new EscoApiClient(http, options, Log);
            var downloader = new EscoDownloader(api, new EscoPageCache(cacheDirectory, options.Version, Log), options, mode, Log);

            var skills = await downloader.DownloadAsync(EscoListing.Skills, cancellationToken);
            var groups = await downloader.DownloadAsync(EscoListing.Groups, cancellationToken);
            var occupations = await downloader.DownloadAsync(EscoListing.Occupations, cancellationToken);

            // 2. One deduplicated catalogue.
            var catalogue = EscoCatalogueBuilder.Build(skills.Concepts, groups.Concepts, occupations.Concepts);
            PrintCatalogue(catalogue, Log);

            // 3. Compare with the database.
            await using var scope = services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var sync = new EscoDatabaseSync(db, Log);

            var snapshot = flags.NoDatabase ? CatalogueSnapshot.Empty : await sync.LoadSnapshotAsync(cancellationToken);
            var plan = EscoSyncPlanner.Plan(catalogue, snapshot, options.MaxDeactivationFraction, flags.AllowMassDeactivation, flags.AllowMassDeletion);
            PrintPlan(plan, snapshot, Log);

            if (plan.IsBlocked)
            {
                Console.Error.WriteLine(plan.BlockedReason);
                Console.Error.WriteLine("Nothing was written.");
                return 1;
            }
            if (flags.DryRun)
            {
                Log("Dry run: nothing was written.");
                return 0;
            }

            // 4. Apply in one transaction.
            await sync.ApplyAsync(plan, snapshot, DateTime.UtcNow, cancellationToken);
            Log($"Import done{(plan.Warnings.Count > 0 ? $" with {plan.Warnings.Count} warnings, see above" : "")}. New skills start disabled (IsEnabled = false): curation stays a dev decision.");
            return 0;
        }

        private static void PrintCatalogue(EscoCatalogue catalogue, Action<string> log)
        {
            var r = catalogue.Report;
            var groups = catalogue.Skills.Count(s => s.Kind == CatalogueKind.Group);
            log($"Catalogue: {catalogue.Skills.Count - groups} skills, {groups} groups, {catalogue.Occupations.Count} occupations, " +
                $"{catalogue.Hierarchy.Count} hierarchy links, {catalogue.Relations.Count} relations, {catalogue.Labels.Count} labels, " +
                $"{catalogue.Collections.Count} collection memberships, {catalogue.OccupationSkills.Count} occupation skills");
            log($"Cleaned up: {r.MergedLinks} links seen from both ends merged, {r.MergedLabels} duplicate labels merged, " +
                $"{r.EssentialOverOptional} essential-over-optional, {r.DanglingLinks} dangling links, {r.SelfLinks} self links, " +
                $"{r.SkippedItems} items skipped, {r.DuplicateItems} duplicate items, {r.GroupSkillConflicts} group/skill conflicts, " +
                $"{r.SkippedLabels} labels skipped, {r.TruncatedTexts} texts shortened");
            log("Collections: " + string.Join(", ", r.Collections.OrderByDescending(c => c.Value).Select(c => $"{c.Key} ({c.Value})")));
        }

        private static void PrintPlan(EscoSyncPlan plan, CatalogueSnapshot snapshot, Action<string> log)
        {
            log($"Database now: {snapshot.Skills.Count} ESCO skills/groups ({snapshot.Skills.Count(s => s.IsActive)} active), " +
                $"{snapshot.Occupations.Count} occupations");
            log($"Plan  skills/groups     +{plan.Skills.Inserted.Count} ~{plan.Skills.Updated.Count} deactivate {plan.Skills.Deactivated.Count} (unchanged {plan.Skills.Unchanged}, skipped but kept {plan.Skills.Kept.Count})");
            log($"      hierarchy         {Links(plan.Hierarchy)}");
            log($"      relations         {Links(plan.Relations)}");
            log($"      labels            {Links(plan.Labels)}");
            log($"      collections       {Links(plan.Collections)}");
            log($"      occupations       +{plan.Occupations.Inserted.Count} ~{plan.Occupations.Updated.Count} deactivate {plan.Occupations.Deactivated.Count} (unchanged {plan.Occupations.Unchanged}, skipped but kept {plan.Occupations.Kept.Count})");
            log($"      occupation skills {Links(plan.OccupationSkills)}");

            foreach (var warning in plan.Warnings.Take(MaxPrintedWarnings))
            {
                log($"WARNING {warning}");
            }
            if (plan.Warnings.Count > MaxPrintedWarnings)
            {
                log($"WARNING … and {plan.Warnings.Count - MaxPrintedWarnings} more skipped items");
            }

            static string Links<TDesired, TExisting>(LinkChanges<TDesired, TExisting> changes) =>
                $"+{changes.Added.Count} ~{changes.Changed.Count} -{changes.Removed.Count}";
        }

        private static bool TryParse(IEnumerable<string> args, out Flags flags, out string? error)
        {
            flags = new Flags();
            error = null;

            foreach (var arg in args)
            {
                switch (arg.ToLowerInvariant())
                {
                    case "--dry-run": flags.DryRun = true; break;
                    case "--no-database": flags.NoDatabase = true; flags.DryRun = true; break;
                    case "--offline": flags.Offline = true; break;
                    case "--refresh": flags.Refresh = true; break;
                    case "--allow-mass-deactivation": flags.AllowMassDeactivation = true; break;
                    case "--allow-mass-deletion": flags.AllowMassDeletion = true; break;
                    case "--help": flags.Help = true; break;
                    default:
                        error = $"Unknown option '{arg}'.";
                        return false;
                }
            }

            if (flags.Offline && flags.Refresh)
            {
                error = "--offline and --refresh can't be combined.";
                return false;
            }
            return true;
        }

        private sealed class Flags
        {
            public bool DryRun { get; set; }
            public bool NoDatabase { get; set; }
            public bool Offline { get; set; }
            public bool Refresh { get; set; }
            public bool AllowMassDeactivation { get; set; }
            public bool AllowMassDeletion { get; set; }
            public bool Help { get; set; }
        }
    }
}
