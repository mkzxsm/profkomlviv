namespace ProfkomBackend.Utils
{
    /// <summary>
    /// Безпечне видалення завантажених файлів.
    /// Видаляє лише файли, що фізично лежать у uploads/&lt;kind&gt;/ і на які посилається URL виду "/uploads/&lt;kind&gt;/&lt;file&gt;".
    /// Будь-які інші значення (зовнішні URL, "appsettings.json", шляхи з іншої теки тощо) ігноруються.
    /// </summary>
    public static class UploadPaths
    {
        public static bool TryDeleteUpload(string contentRoot, string kind, string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;

            var prefix = $"/uploads/{kind}/";
            if (!url.StartsWith(prefix, StringComparison.Ordinal)) return false;

            var fileName = url.Substring(prefix.Length);
            if (fileName.Length == 0 || fileName != Path.GetFileName(fileName)) return false;

            var uploadDir = Path.GetFullPath(Path.Combine(contentRoot, "uploads", kind)) + Path.DirectorySeparatorChar;
            var fullPath = Path.GetFullPath(Path.Combine(uploadDir, fileName));
            if (!fullPath.StartsWith(uploadDir, StringComparison.Ordinal)) return false;

            if (!File.Exists(fullPath)) return false;
            File.Delete(fullPath);
            return true;
        }
    }
}
