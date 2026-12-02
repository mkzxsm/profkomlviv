using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace ProfkomBackend.Services.Signature
{
    /// <summary>
    /// Файлове сховище підписаних контейнерів: {StorageRoot}/{year}/{category}/{documentInstanceId}_{sessionId}.p7s.
    /// Каталог не публікується як статичні файли; доступ до файлів лише через авторизовані ендпоінти.
    /// </summary>
    public partial class SignatureStorage
    {
        private readonly string _root;

        public SignatureStorage(IWebHostEnvironment env, IOptions<SignatureOptions> options)
        {
            _root = Path.GetFullPath(Path.Combine(env.ContentRootPath, options.Value.StorageRoot));
        }

        public string Root => _root;

        /// <returns>Шлях відносно кореня сховища (з '/' як роздільником).</returns>
        public async Task<string> SaveAsync(string documentInstanceId, string sessionId, string? category,
            DateTime signedAtUtc, SignedContainer container, CancellationToken ct)
        {
            var dir = Path.Combine(signedAtUtc.Year.ToString("D4"), SafeSegment(category, "general"));
            var fileName = $"{SafeSegment(documentInstanceId, "document")}_{SafeSegment(sessionId, "session")}{container.FileExtension}";
            var relative = Path.Combine(dir, fileName).Replace('\\', '/');
            var full = Resolve(relative);

            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            var temp = full + ".tmp-" + Guid.NewGuid().ToString("N");
            await File.WriteAllBytesAsync(temp, container.Content, ct);
            File.Move(temp, full, overwrite: true);
            return relative;
        }

        public async Task<byte[]?> ReadAsync(string relativePath, CancellationToken ct)
        {
            var full = Resolve(relativePath);
            return File.Exists(full) ? await File.ReadAllBytesAsync(full, ct) : null;
        }

        public static string Sha256Base64(byte[] content) => Convert.ToBase64String(SHA256.HashData(content));

        private string Resolve(string relativePath)
        {
            var full = Path.GetFullPath(Path.Combine(_root, relativePath));
            if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException("Signature container path escapes the storage root.");
            return full;
        }

        private static string SafeSegment(string? value, string fallback)
        {
            var cleaned = UnsafeChars().Replace(value ?? string.Empty, "_").Trim('.', '_');
            if (cleaned.Length == 0) return fallback;
            return cleaned.Length > 100 ? cleaned[..100] : cleaned;
        }

        [GeneratedRegex(@"[^A-Za-z0-9_\-.]")]
        private static partial Regex UnsafeChars();
    }
}
