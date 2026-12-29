using System.IO.Compression;
using System.Text;

namespace ehb_connect.Esco
{
    /// <summary>
    /// Raw ESCO responses on disk, gzip-compressed, one file per page:
    /// <c>{root}/{version}/{listing}/limit-{size}/page-0000.json.gz</c>.
    /// Raw, so a parser fix never needs a new download. A released ESCO version never changes,
    /// so the cache never expires; the importer's --refresh option downloads again anyway.
    /// </summary>
    public sealed class EscoPageCache
    {
        private readonly string _root;
        private readonly string _version;
        private readonly Action<string>? _log;

        public EscoPageCache(string rootDirectory, string version, Action<string>? log = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
            if (!EscoOptions.IsValidVersion(version))
            {
                // The version becomes a folder name: only "v1.2.0"-style values, so no path tricks.
                throw new ArgumentException("ESCO version must look like v1.2.0.", nameof(version));
            }

            _root = Path.GetFullPath(rootDirectory);
            _version = version;
            _log = log;
        }

        public string PathFor(EscoListing listing, int pageSize, int pageIndex) =>
            Path.Combine(_root, _version, listing.Name, $"limit-{pageSize}", $"page-{pageIndex:D4}.json.gz");

        /// <summary>The cached page, or null when it isn't cached. A damaged file counts as not cached.</summary>
        public async Task<string?> TryReadAsync(EscoListing listing, int pageSize, int pageIndex, CancellationToken cancellationToken)
        {
            var path = PathFor(listing, pageSize, pageIndex);
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                await using var file = File.OpenRead(path);
                await using var gzip = new GZipStream(file, CompressionMode.Decompress);
                using var reader = new StreamReader(gzip, Encoding.UTF8);
                return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException)
            {
                _log?.Invoke($"Cache file {path} is damaged ({ex.GetType().Name}); ignoring it.");
                return null;
            }
        }

        /// <summary>
        /// Writes to a temporary file first and then renames it, so an interrupted run never leaves
        /// a half-written page that a later run would trust.
        /// </summary>
        public async Task WriteAsync(EscoListing listing, int pageSize, int pageIndex, string json, CancellationToken cancellationToken)
        {
            var path = PathFor(listing, pageSize, pageIndex);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = $"{path}.{Guid.NewGuid():N}.tmp";

            try
            {
                await using (var file = File.Create(temp))
                await using (var gzip = new GZipStream(file, CompressionLevel.Optimal))
                await using (var writer = new StreamWriter(gzip, new UTF8Encoding(false)))
                {
                    await writer.WriteAsync(json.AsMemory(), cancellationToken).ConfigureAwait(false);
                }
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    File.Delete(temp);
                }
            }
        }
    }
}
