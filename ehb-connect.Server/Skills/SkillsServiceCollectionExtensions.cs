using ehb_connect.Matching;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace ehb_connect.Server.Skills
{
    public static class SkillsServiceCollectionExtensions
    {
        /// <summary>Services behind the skills API (docs/features/skills-model-design.md, PR 3).</summary>
        public static IServiceCollection AddSkillsApi(this IServiceCollection services, IConfiguration configuration)
        {
            // Optional "SkillGraph" config section; checked at startup, not on the first request.
            services.AddOptions<SkillGraphCacheOptions>()
                .Bind(configuration.GetSection(SkillGraphCacheOptions.SectionName))
                .Validate(o => o.CheckInterval > TimeSpan.Zero, "SkillGraph:CheckInterval must be positive.")
                .ValidateOnStart();

            services.TryAddSingleton(TimeProvider.System);
            services.AddScoped<ISkillGraphSource, EfSkillGraphSource>();
            services.AddSingleton<ISkillGraphProvider, SkillGraphCache>();

            // Optional "Matching" section: the matcher's scores and weights (MatchingOptions). Without it
            // the defaults apply. Out-of-range values stop the app at startup.
            services.AddOptions<MatchingOptions>()
                .Bind(configuration.GetSection("Matching"))
                .Validate(IsValid, "Matching options are out of range (see MatchingOptions).")
                .ValidateOnStart();
            // The matcher is stateless and has no database access: one instance for the whole app.
            services.AddSingleton<IMatchingService>(sp =>
                new HierarchyMatchingService(sp.GetRequiredService<IOptions<MatchingOptions>>().Value));

            services.AddScoped<SkillSearchService>();
            services.AddScoped<ProjectMatchingService>();
            services.AddScoped<SkillCurationService>();

            return services;
        }

        private static bool IsValid(MatchingOptions options)
        {
            try
            {
                options.Validate();
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }
    }
}
