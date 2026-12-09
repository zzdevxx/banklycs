using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Google.Protobuf;
using Microsoft.Data.Sqlite;
using Pro.SerializationInterop.RVProtoData;

namespace Banklycs
{
    public class SongCatalogItem
    {
        public string filename { get; set; } = "";
        public string pro { get; set; } = "";
        public string title { get; set; } = "";
        public string artist { get; set; } = "";
        public string category { get; set; } = "";
        public string search_index { get; set; } = "";
    }

    public class LyricsGroup
    {
        public string header { get; set; } = "";
        public List<List<string>> slides { get; set; } = new List<List<string>>();
    }

    public class LyricsResponse
    {
        public string filename { get; set; } = "";
        public string title { get; set; } = "";
        public List<LyricsGroup> groups { get; set; } = new List<LyricsGroup>();
        public string raw { get; set; } = "";
    }

    public class PlaylistDeleteRequest
    {
        public string? name { get; set; }
    }

    public class InjectRequest
    {
        // Null/kosong = mode compile-only: lagu dikompilasi ke library tanpa
        // membuat/mengganti playlist (dipakai migrasi dan perbaikan massal).
        // Sengaja tanpa default value: default string memaksa playlist baru
        // dibuat walau pemanggil tidak mengirim "name" sama sekali.
        public string? name { get; set; }
        public List<string> songs { get; set; } = new List<string>();
        public string workspace { get; set; } = "";
        // Opsional: peta nama lagu -> "praise"/"worship" untuk memilih slide
        // template per lagu. Tanpa ini semua lagu pakai template aktif (praise).
        public Dictionary<string, string>? styles { get; set; }
        // Opsional: peta nama lagu -> teks lirik inline (format bank: BLANK +
        // header grup). Menang atas isi database; dipakai untuk varian terpotong
        // (struktur sesi ibadah) dan lagu yang belum ada di katalog.
        public Dictionary<string, string>? contents { get; set; }
    }

    public static class StudioServer
    {
        private static string ResolveStyle(Dictionary<string, string>? styles, string cleanName)
        {
            if (styles == null || styles.Count == 0) return "praise";
            foreach (var kv in styles)
            {
                string k = kv.Key.Trim();
                if (k.Equals(cleanName, StringComparison.OrdinalIgnoreCase)
                    || k.Equals(cleanName + ".txt", StringComparison.OrdinalIgnoreCase)
                    || k.Equals(cleanName + ".pro", StringComparison.OrdinalIgnoreCase))
                {
                    return kv.Value?.Trim().ToLowerInvariant() ?? "praise";
                }
            }
            return "praise";
        }

        private static List<SongCatalogItem> Catalog = new List<SongCatalogItem>();
        private static DateTime CatalogLoadedAt = DateTime.MinValue;
        private static int CatalogVersion = 0;
        private static readonly object CatalogLock = new object();
        private static readonly object InjectLock = new object();
        private static bool ThemeEnsured = false;
        private static string ProjectRoot = "";
        private static string DatabasePath = "";
        private static string DatabaseDir = "";
        private static string ProDir = "";
        private static string AppDir = "";
        private static string? ProPresenterDir = null;
        private static string? CachedCheckoutRoot = null;
        private static string? CachedCheckoutAppDataDir = null;
        private static bool CheckoutAppDataProbed = false;
        private static string? CachedInstalledRoot = null;
        private static bool InstalledRootProbed = false;

        // ----- Settings + dual update channels (app v2.x / database timestamp) -----
        private const string AppVersion = "4.0";
        private const string AppReleaseApiUrl = "https://api.github.com/repos/zzdevxx/banklycs/releases/latest";
        private const string DbManifestRemoteUrl = "https://raw.githubusercontent.com/zzdevxx/banklycs/master/database/db_manifest.json";
        private static readonly HttpClient UpdateHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        private static string ConfigDir = "";
        private static string ConfigPath = "";
        private static string InjectStatePath = "";
        private static Dictionary<string, string> InjectState = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static bool AppAutoCheck = true;
        private static bool DbAutoCheck = true;
        private static bool ProtectUserEdits = true;

        // A plain StartsWith() prefix check accepts a sibling directory whose name
        // merely begins with the root ("...\app" vs "...\app2"). Compare against the
        // root with a trailing separator instead.
        internal static bool IsUnder(string candidateFullPath, string rootFullPath)
        {
            if (string.IsNullOrEmpty(candidateFullPath) || string.IsNullOrEmpty(rootFullPath)) return false;
            string root = Path.GetFullPath(rootFullPath);
            if (!root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
            {
                root += Path.DirectorySeparatorChar;
            }
            string candidate = Path.GetFullPath(candidateFullPath);
            return candidate.StartsWith(root, StringComparison.OrdinalIgnoreCase)
                || candidate.Equals(root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
        }

        public static string SanitizeDiskFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "Presentation";
            char[] invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
            {
                if (c == '"' || c == '?' || c == '*' || c == '<' || c == '>') continue;
                if (c == ':' || c == '/' || c == '\\' || c == '|')
                {
                    sb.Append(" - ");
                }
                else if (invalid.Contains(c))
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(c);
                }
            }
            string res = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
            res = Regex.Replace(res, @"\s*-\s*-\s*", " - ").Trim('-', ' ');
            return string.IsNullOrEmpty(res) ? "Presentation" : res;
        }

        public static string? ResolveCheckoutRoot()
        {
            ResolveCheckoutAppDataDir();
            return CachedCheckoutRoot;
        }

        public static string? ResolveInstalledRoot()
        {
            if (InstalledRootProbed)
            {
                return CachedInstalledRoot;
            }

            string baseDirectory = AppContext.BaseDirectory;
            if (File.Exists(Path.Combine(baseDirectory, "database", "banklycs.db")))
            {
                CachedInstalledRoot = baseDirectory;
            }

            InstalledRootProbed = true;
            return CachedInstalledRoot;
        }

        public static string LastPortPathFor(string rootPath)
        {
            string? installedRoot = ResolveInstalledRoot();
            if (installedRoot is not null && string.Equals(rootPath, installedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(ResolveAppDataDir(), "last_port.txt");
            }
            return Path.Combine(rootPath, "engine", "last_port.txt");
        }

        public static string ThemeTemplatePathFor(string rootPath)
        {
            string? installedRoot = ResolveInstalledRoot();
            if (installedRoot is not null && string.Equals(rootPath, installedRoot, StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(rootPath, "ThemeTemplate");
            }
            return Path.Combine(rootPath, "engine", "ThemeTemplate");
        }

        public static string FontPathFor(string rootPath)
        {
            // Both layouts ship tools/fonts beside the payload root.
            return Path.Combine(rootPath, "tools", "fonts", "CMGSans-Bold.ttf");
        }

        private static string? ResolveCheckoutAppDataDir()
        {
            if (CheckoutAppDataProbed)
            {
                return CachedCheckoutAppDataDir;
            }

            DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null)
            {
                if (File.Exists(Path.Combine(dir.FullName, "desktop", "Banklycs.App.csproj")))
                {
                    CachedCheckoutRoot = dir.FullName;
                    CachedCheckoutAppDataDir = Path.Combine(dir.FullName, ".appdata");
                    break;
                }
                dir = dir.Parent;
            }

            CheckoutAppDataProbed = true;
            return CachedCheckoutAppDataDir;
        }

        public static string ResolveAppDataDir()
        {
            string? overridePath = Environment.GetEnvironmentVariable("BANKLYCS_APPDATA_DIR");
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                string candidate = overridePath.Trim();
                if (!Path.IsPathFullyQualified(candidate))
                {
                    throw new ArgumentException("BANKLYCS_APPDATA_DIR must be an absolute path.", nameof(overridePath));
                }
                return Path.GetFullPath(candidate);
            }

            string? checkoutAppData = ResolveCheckoutAppDataDir();
            if (!string.IsNullOrEmpty(checkoutAppData))
            {
                return checkoutAppData;
            }

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Banklycs");
        }

        public static string ResolveProPresenterDir()
        {
            try
            {
                string? envOverride = Environment.GetEnvironmentVariable("BANKLYCS_PROPRESENTER_DIR");
                if (!string.IsNullOrWhiteSpace(envOverride) && Directory.Exists(envOverride))
                {
                    return Path.GetFullPath(envOverride);
                }

                // Candidate roots x localized Documents names. ProPresenter 7 keeps its
                // data under <Documents>\ProPresenter, but Known Folder Move and
                // non-English Windows installations rename the Documents segment.
                string[] docNames = { "Documents", "Dokumen", "Documentos", "Dokumente", "Documenti" };
                var candidates = new List<string>();

                string personal = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
                if (!string.IsNullOrEmpty(personal))
                    candidates.Add(Path.Combine(personal, "ProPresenter"));

                foreach (string envName in new[] { "OneDrive", "OneDriveConsumer" })
                {
                    string? root = Environment.GetEnvironmentVariable(envName);
                    if (string.IsNullOrEmpty(root)) continue;
                    foreach (string doc in docNames)
                        candidates.Add(Path.Combine(root, doc, "ProPresenter"));
                }

                string? userProfile = Environment.GetEnvironmentVariable("USERPROFILE");
                if (!string.IsNullOrEmpty(userProfile))
                {
                    foreach (string doc in docNames)
                    {
                        candidates.Add(Path.Combine(userProfile, doc, "ProPresenter"));
                        candidates.Add(Path.Combine(userProfile, "OneDrive", doc, "ProPresenter"));
                    }
                }

                foreach (string cand in candidates)
                {
                    if (Directory.Exists(cand)) return cand;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Gagal mendeteksi path ProPresenter: {ex.Message}");
            }

            return "";
        }

        private static string DetermineCategory(string name)
        {
            string upper = name.ToUpperInvariant();
            if (Regex.IsMatch(upper, @"\bKJ\s*\d+")) return "KJ";
            if (Regex.IsMatch(upper, @"\bNKB\s*\d+")) return "NKB";
            if (Regex.IsMatch(upper, @"\bPKJ\s*\d+")) return "PKJ";
            if (Regex.IsMatch(upper, @"\bKK\s*\d+")) return "KK";
            if (Regex.IsMatch(upper, @"\bBE\s*\d+")) return "BE";
            if (Regex.IsMatch(upper, @"\bKLIK\s*\d+")) return "KLIK";
            if (Regex.IsMatch(upper, @"\bNNBT\s*\d+")) return "NNBT";
            if (upper.Contains("KIDUNG JAWA") || upper.Contains("PASAMUWAN")) return "JAWA";
            if (upper.Contains("HILLSONG") || upper.Contains("BETHEL") || upper.Contains("ELEVATION") ||
                upper.Contains("PLANETSHAKERS") || upper.Contains("TOMLIN") || upper.Contains("REDMAN") ||
                upper.Contains("WICKHAM") || upper.Contains("GAITHER"))
                return "EN";
            return "ID";
        }

        public static void LoadCatalog()
        {
            Stopwatch sw = Stopwatch.StartNew();
            List<SongCatalogItem> items = new List<SongCatalogItem>(25000);

            if (File.Exists(DatabasePath))
            {
                Console.WriteLine($"[CATALOG] Memuat seluruh katalog dari SQLite Database: {DatabasePath}...");
                try
                {
                    string connStr = new SqliteConnectionStringBuilder
                    {
                        DataSource = DatabasePath,
                        Mode = SqliteOpenMode.ReadOnly
                    }.ToString();

                    using var conn = new SqliteConnection(connStr);
                    conn.Open();
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT id, filename, title, artist, category FROM songs ORDER BY title COLLATE NOCASE;";
                    using var reader = cmd.ExecuteReader();
                    while (reader.Read())
                    {
                        string filename = reader.GetString(1);
                        string title = reader.GetString(2);
                        string artist = reader.IsDBNull(3) ? "" : reader.GetString(3);
                        string cat = reader.IsDBNull(4) ? "ID" : reader.GetString(4);
                        string baseName = Path.GetFileNameWithoutExtension(filename);
                        string searchIdx = $"{title} {artist} {baseName}".ToLowerInvariant();

                        items.Add(new SongCatalogItem
                        {
                            filename = filename,
                            pro = baseName + ".pro",
                            title = title,
                            artist = artist,
                            category = string.IsNullOrEmpty(cat) ? DetermineCategory(baseName) : cat,
                            search_index = searchIdx
                        });
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Gagal membaca SQLite database: {ex.Message}");
                }
            }

            // Fallback: scan disk folder if SQLite is missing or empty
            if (items.Count == 0 && Directory.Exists(DatabaseDir))
            {
                Console.WriteLine($"[CATALOG] Fallback memindai folder database: {DatabaseDir}...");
                try
                {
                    foreach (string filePath in Directory.EnumerateFiles(DatabaseDir, "*.txt", SearchOption.TopDirectoryOnly))
                    {
                        string filename = Path.GetFileName(filePath);
                        string baseName = Path.GetFileNameWithoutExtension(filePath);
                        string title = baseName;
                        string artist = "";

                        int dashIdx = baseName.IndexOf(" - ", StringComparison.Ordinal);
                        if (dashIdx > 0)
                        {
                            title = baseName.Substring(0, dashIdx).Trim();
                            artist = baseName.Substring(dashIdx + 3).Trim();
                        }

                        string cat = DetermineCategory(baseName);
                        string searchIdx = $"{title} {artist} {baseName}".ToLowerInvariant();

                        items.Add(new SongCatalogItem
                        {
                            filename = filename,
                            pro = baseName + ".pro",
                            title = title,
                            artist = artist,
                            category = cat,
                            search_index = searchIdx
                        });
                    }
                    items.Sort((a, b) => string.Compare(a.title, b.title, StringComparison.OrdinalIgnoreCase));
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Gagal memindai fallback txt: {ex.Message}");
                }
            }

            lock (CatalogLock)
            {
                Catalog = items;
                CatalogLoadedAt = DateTime.UtcNow;
                CatalogVersion++;
            }
            sw.Stop();
            Console.WriteLine($"[CATALOG] Sukses memuat {Catalog.Count:N0} lagu ke RAM dalam {sw.ElapsedMilliseconds} ms!");
        }

        private static void EnsureProPresenterBanklycsTheme()
        {
            if (ThemeEnsured) return;
            if (string.IsNullOrEmpty(ProPresenterDir) || !Directory.Exists(ProPresenterDir)) return;
            try
            {
                string banklycsThemeDir = Path.Combine(ProPresenterDir, "Themes", "Banklycs");
                string banklycsThemeFile = Path.Combine(banklycsThemeDir, "Theme");
                string srcTemplate = ThemeTemplatePathFor(ProjectRoot);

                // Bump when engine/ThemeTemplate content changes so existing installs re-inject once.
                const string ThemeVersion = "2";
                string versionMarker = Path.Combine(banklycsThemeDir, ".theme-version");

                if (File.Exists(srcTemplate))
                {
                    // The official template ships Praise/Worship/Bible. A copy is needed when the
                    // file is missing, a slide is missing, or the installed copy predates the
                    // current template version (marker absent or older).
                    bool needCopy = !File.Exists(banklycsThemeFile);
                    if (!needCopy)
                    {
                        try
                        {
                            string installedVersion = File.Exists(versionMarker)
                                ? File.ReadAllText(versionMarker).Trim()
                                : "";
                            if (installedVersion != ThemeVersion)
                            {
                                needCopy = true;
                            }
                            else
                            {
                                byte[] bBytes = File.ReadAllBytes(banklycsThemeFile);
                                var bDoc = Template.Types.Document.Parser.ParseFrom(bBytes);
                                byte[] sBytes = File.ReadAllBytes(srcTemplate);
                                var sDoc = Template.Types.Document.Parser.ParseFrom(sBytes);
                                needCopy = sDoc.Slides.Any(src =>
                                    !bDoc.Slides.Any(s => s.Name.Equals(src.Name, StringComparison.OrdinalIgnoreCase)));
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[WARN] Gagal membaca Banklycs Theme file: {ex.Message}");
                            needCopy = true;
                        }
                    }

                    if (needCopy)
                    {
                        Directory.CreateDirectory(banklycsThemeDir);
                        if (File.Exists(banklycsThemeFile))
                        {
                            string backup = banklycsThemeFile + ".bak";
                            File.Copy(banklycsThemeFile, backup, overwrite: true);
                            Console.WriteLine($"[THEME] Backup tema lama: {backup}");
                        }
                        File.Copy(srcTemplate, banklycsThemeFile, overwrite: true);
                        Program.WriteAllTextAtomic(versionMarker, ThemeVersion);
                        Console.WriteLine($"[THEME] Auto-injected official Banklycs Theme v{ThemeVersion} to ProPresenter: {banklycsThemeFile}");
                    }
                }

                // Prune Praise & Worship from zz Theme once if present, leaving ONLY Bible
                string zzThemeFile = Path.Combine(ProPresenterDir, "Themes", "zz", "Theme");
                if (File.Exists(zzThemeFile))
                {
                    try
                    {
                        byte[] zzBytes = File.ReadAllBytes(zzThemeFile);
                        var zzDoc = Template.Types.Document.Parser.ParseFrom(zzBytes);
                        bool hasPraiseOrWorship = zzDoc.Slides.Any(s => s.Name.Contains("Praise") || s.Name.Contains("Worship"));
                        if (hasPraiseOrWorship)
                        {
                            string zzBackup = zzThemeFile + ".bak-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                            File.Copy(zzThemeFile, zzBackup, overwrite: false);
                            var keepZz = zzDoc.Slides.Where(s => !s.Name.Contains("Praise") && !s.Name.Contains("Worship")).ToList();
                            zzDoc.Slides.Clear();
                            zzDoc.Slides.AddRange(keepZz);
                            // Atomic: ProPresenter holds this file open, so a partial write
                            // would leave the playlist/theme document unreadable.
                            Program.WriteAllBytesAtomic(zzThemeFile, zzDoc.ToByteArray());
                            Console.WriteLine($"[THEME] Pruned duplicate Praise/Worship from zz Theme (backup: {zzBackup}).");
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[WARN] Gagal memangkas tema zz: {ex.Message}");
                    }
                }

                ThemeEnsured = true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Gagal menyinkronkan tema Banklycs: {ex.Message}");
            }
        }

        // ==========================================================
        // Settings persistence, update channels, inject protection
        // ==========================================================

        private static string DbManifestLocalPath => Path.Combine(
            Path.GetDirectoryName(DatabasePath) ?? ProjectRoot, "db_manifest.json");

        private static void LoadAppConfig()
        {
            try
            {
                if (!File.Exists(ConfigPath)) return;
                using var doc = JsonDocument.Parse(File.ReadAllText(ConfigPath));
                if (doc.RootElement.TryGetProperty("app_auto_check", out var a)) AppAutoCheck = a.GetBoolean();
                if (doc.RootElement.TryGetProperty("db_auto_check", out var b)) DbAutoCheck = b.GetBoolean();
                if (doc.RootElement.TryGetProperty("protect_user_edits", out var c)) ProtectUserEdits = c.GetBoolean();
                if (doc.RootElement.TryGetProperty("active_theme", out var t))
                {
                    string? chosenTheme = t.GetString();
                    if (!string.IsNullOrWhiteSpace(chosenTheme))
                    {
                        Program.ActiveSlideTemplateName = chosenTheme.Trim();
                        Program.ResetThemeCache();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] config.json tidak valid, memakai default: {ex.Message}");
            }
        }

        private static void SaveAppConfig()
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                var obj = new
                {
                    app_auto_check = AppAutoCheck,
                    db_auto_check = DbAutoCheck,
                    protect_user_edits = ProtectUserEdits,
                    active_theme = Program.ActiveSlideTemplateName
                };
                Program.WriteAllTextAtomic(ConfigPath, JsonSerializer.Serialize(obj, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Gagal menyimpan config: {ex.Message}");
            }
        }

        private static void LoadInjectState()
        {
            try
            {
                if (!File.Exists(InjectStatePath)) return;
                var loaded = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(InjectStatePath));
                if (loaded != null) InjectState = new Dictionary<string, string>(loaded, StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
                // Corrupt state: start empty. Protection then treats every existing
                // file as possibly user-edited, which is the safe direction.
            }
        }

        private static void SaveInjectState()
        {
            try
            {
                Directory.CreateDirectory(ConfigDir);
                Program.WriteAllTextAtomic(InjectStatePath, JsonSerializer.Serialize(InjectState));
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Gagal menyimpan inject state: {ex.Message}");
            }
        }

        private static string Sha256File(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
        }

        private sealed class DbManifest
        {
            public string version { get; set; } = "";
            public string sha256 { get; set; } = "";
            public long size { get; set; }
            public string url { get; set; } = "";
        }

        private static DbManifest? ReadLocalDbManifest()
        {
            try
            {
                if (!File.Exists(DbManifestLocalPath)) return null;
                return JsonSerializer.Deserialize<DbManifest>(File.ReadAllText(DbManifestLocalPath),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch { return null; }
        }

        // Update checks hit GitHub on every call otherwise; a short in-memory cache
        // keeps the unauthenticated API budget (60/h) intact while manual rechecks
        // still converge within minutes.
        private static readonly object UpdateCacheLock = new object();
        private static readonly TimeSpan UpdateCacheTtl = TimeSpan.FromMinutes(5);
        private static DbManifest? CachedRemoteManifest;
        private static DateTime CachedManifestAt = DateTime.MinValue;
        private static (string latestTag, bool available, string error)? CachedAppRelease;
        private static DateTime CachedAppReleaseAt = DateTime.MinValue;

        private static DbManifest? FetchRemoteDbManifest()
        {
            lock (UpdateCacheLock)
            {
                if (CachedRemoteManifest != null && DateTime.UtcNow - CachedManifestAt < UpdateCacheTtl)
                    return CachedRemoteManifest;
            }
            DbManifest? fetched;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, DbManifestRemoteUrl);
                req.Headers.UserAgent.ParseAdd("Banklycs-Engine");
                using var res = UpdateHttp.SendAsync(req).GetAwaiter().GetResult();
                if (!res.IsSuccessStatusCode) return null;
                string body = res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                fetched = JsonSerializer.Deserialize<DbManifest>(body,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch { return null; }
            if (fetched != null)
            {
                lock (UpdateCacheLock)
                {
                    CachedRemoteManifest = fetched;
                    CachedManifestAt = DateTime.UtcNow;
                }
            }
            return fetched;
        }

        private static (string latestTag, bool available, string error) CheckLatestAppRelease()
        {
            lock (UpdateCacheLock)
            {
                if (CachedAppRelease != null && DateTime.UtcNow - CachedAppReleaseAt < UpdateCacheTtl)
                    return CachedAppRelease.Value;
            }
            var result = CheckLatestAppReleaseUncached();
            lock (UpdateCacheLock)
            {
                CachedAppRelease = result;
                CachedAppReleaseAt = DateTime.UtcNow;
            }
            return result;
        }

        private static (string latestTag, bool available, string error) CheckLatestAppReleaseUncached()
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, AppReleaseApiUrl);
                req.Headers.UserAgent.ParseAdd("Banklycs-Engine");
                using var res = UpdateHttp.SendAsync(req).GetAwaiter().GetResult();
                if (!res.IsSuccessStatusCode) return ("", false, $"GitHub API HTTP {(int)res.StatusCode}");
                string body = res.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                using var doc = JsonDocument.Parse(body);
                string? tag = doc.RootElement.GetProperty("tag_name").GetString();
                if (string.IsNullOrWhiteSpace(tag)) return ("", false, "Tag rilis tidak terbaca");
                string digits = tag.TrimStart('v', 'V');
                // System.Version, bukan double: "2.10" sebagai double = 2.1 sehingga
                // pembandingan versi harus memakai komponen numerik terpisah.
                if (!System.Version.TryParse(digits, out System.Version? latest))
                    return ("", false, $"Tag tidak dikenali: {tag}");
                if (!System.Version.TryParse(AppVersion, out System.Version? current)) current = new System.Version(0, 0);
                return (tag, latest > current, "");
            }
            catch (Exception ex)
            {
                return ("", false, ex.Message);
            }
        }

        public static void Start(string rootPath, int preferredPort = 5050, bool openBrowser = true, Action<int>? onListeningPort = null)
        {
            ProjectRoot = rootPath;
            DatabasePath = Path.Combine(ProjectRoot, "database", "banklycs.db");
            DatabaseDir = Path.Combine(ProjectRoot, "database", "txt");
            if (!Directory.Exists(DatabaseDir))
            {
                DatabaseDir = Path.Combine(ProjectRoot, "database");
            }
            ProDir = Path.Combine(ProjectRoot, "database", "pro");
            if (!Directory.Exists(ProDir))
            {
                ProDir = Path.Combine(ProjectRoot, "engine", "PRO");
            }
            AppDir = Path.Combine(ProjectRoot, "app");

            ConfigDir = ResolveAppDataDir();
            Directory.CreateDirectory(ConfigDir);

            try
            {
                string portFile = LastPortPathFor(ProjectRoot);
                if (Directory.Exists(Path.GetDirectoryName(portFile)))
                    File.WriteAllText(portFile, "0");
            }
            catch { /* non-fatal */ }

            ProPresenterDir = ResolveProPresenterDir();
            EnsureProPresenterBanklycsTheme();
            // Fresh ProPresenter profiles have no Banks registration at all; without
            // it injected songs compile but never appear in ProPresenter.
            Program.EnsureLibrariesRegistered(ProPresenterDir);

            ConfigPath = Path.Combine(ConfigDir, "config.json");
            InjectStatePath = Path.Combine(ConfigDir, "inject_state.json");
            LoadAppConfig();
            LoadInjectState();

            LoadCatalog();

            int port = preferredPort;
            HttpListener? listener = null;

            while (port <= preferredPort + 5)
            {
                try
                {
                    listener = new HttpListener();
                    listener.Prefixes.Add($"http://127.0.0.1:{port}/");
                    listener.Start();
                    break;
                }
                catch (HttpListenerException)
                {
                    listener?.Close();
                    port++;
                }
            }

            if (listener == null || !listener.IsListening)
            {
                Console.WriteLine("[ERROR] Tidak dapat membuka port HTTP untuk Studio Console!");
                // Tell the launcher the truth so it does not open a browser at a dead port.
                try
                {
                    File.WriteAllText(LastPortPathFor(ProjectRoot), "0");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Tidak dapat menulis last_port.txt: {ex.Message}");
                }
                onListeningPort?.Invoke(-1);
                Environment.ExitCode = 1;
                return;
            }

            // Handshake for scripts / legacy launchers: the port may not be 5050 when occupied.
            try
            {
                string portFile = LastPortPathFor(ProjectRoot);
                Directory.CreateDirectory(Path.GetDirectoryName(portFile)!);
                File.WriteAllText(portFile, port.ToString());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Tidak dapat menulis last_port.txt: {ex.Message}");
            }

            onListeningPort?.Invoke(port);

            string serverUrl = $"http://127.0.0.1:{port}";
            Console.WriteLine("==============================================================================");
            Console.WriteLine("  BANKLYCS NATIVE STUDIO CONSOLE (C# .NET 10 / ZERO-DEPENDENCY)");
            Console.WriteLine($"  URL              : {serverUrl}");
            Console.WriteLine($"  ProPresenter Dir : {(string.IsNullOrEmpty(ProPresenterDir) ? "[TIDAK TERDETEKSI]" : ProPresenterDir)}");
            Console.WriteLine($"  Database Vault   : {(File.Exists(DatabasePath) ? DatabasePath : DatabaseDir)} ({Catalog.Count:N0} lagu)");
            Console.WriteLine("==============================================================================");
            Console.WriteLine("[INFO] Tekan Ctrl+C untuk menutup server.");

            if (openBrowser)
            {
                Task.Run(() =>
                {
                    Thread.Sleep(400);
                    try
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "msedge",
                            Arguments = $"--app={serverUrl} --start-maximized",
                            UseShellExecute = true
                        });
                    }
                    catch (Exception edgeEx)
                    {
                        Console.WriteLine($"[WARN] Edge app-mode launch failed: {edgeEx.Message}");
                        try
                        {
                            Process.Start(new ProcessStartInfo
                            {
                                FileName = serverUrl,
                                UseShellExecute = true
                            });
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[WARN] Browser launch fallback failed: {ex.Message}");
                        }
                    }
                });
            }

            // Listen loop
            while (listener.IsListening)
            {
                try
                {
                    HttpListenerContext context = listener.GetContext();
                    Task.Run(() => ProcessRequest(context));
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[WARN] Request listener error: {ex.Message}");
                }
            }
        }

        private static string? ReadBodyWithLimit(HttpListenerRequest req, int maxBytes = 1_000_000)
        {
            if (req.ContentLength64 > maxBytes) return null;
            try
            {
                using var ms = new MemoryStream();
                byte[] buffer = new byte[8192];
                int total = 0;
                int read;
                while ((read = req.InputStream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    total += read;
                    if (total > maxBytes) return null;
                    ms.Write(buffer, 0, read);
                }
                return req.ContentEncoding.GetString(ms.ToArray());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[WARN] Gagal membaca body request: {ex.Message}");
                return null;
            }
        }

        // Accept an absent Origin (non-browser client or same-origin navigation) and
        // loopback hosts only. Reject "null", file://, extensions and any host that
        // merely starts with a loopback name.
        private static bool IsLocalOrigin(string origin)
        {
            if (string.IsNullOrEmpty(origin)) return true;
            if (!Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) return false;
            string host = uri.Host.Trim('[', ']');
            return host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase)
                || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || host.Equals("::1", StringComparison.OrdinalIgnoreCase);
        }

        // RFC 9457 Problem Details: application/problem+json and a stable `instance`
        // derived from the request path, so a client can tell two failures apart.
        private static void SendProblem(HttpListenerRequest req, HttpListenerResponse res, int status, string title, string detail)
        {
            var problem = new
            {
                type = $"https://httpstatuses.io/{status}",
                title = title,
                status = status,
                detail = detail,
                instance = req.Url?.AbsolutePath ?? "/"
            };
            SendJson(req, res, problem, status, "application/problem+json; charset=utf-8");
        }

        private static void ProcessRequest(HttpListenerContext context)
        {
            HttpListenerRequest req = context.Request;
            HttpListenerResponse res = context.Response;

            // Security: CORS lockdown to localhost/127.0.0.1 or same-origin local application.
            // Reject any external website origins trying to hijack local APIs.
            // A prefix check is not enough: "http://localhost.evil.com" also starts with
            // "http://localhost", so parse the origin and compare the host exactly.
            string origin = req.Headers["Origin"] ?? "";
            bool isLocalOrigin = IsLocalOrigin(origin);

            if (!isLocalOrigin)
            {
                try
                {
                    SendProblem(req, res, 403, "Forbidden", "Cross-origin requests from external origins are blocked.");
                }
                catch (Exception resEx)
                {
                    Console.WriteLine($"[WARN] Gagal mengirim 403: {resEx.Message}");
                }
                return;
            }

            if (!string.IsNullOrEmpty(origin))
            {
                res.Headers.Add("Access-Control-Allow-Origin", origin);
                res.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                res.Headers.Add("Access-Control-Allow-Headers", "Content-Type");
            }

            if (req.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                res.StatusCode = 204;
                res.Close();
                return;
            }

            string rawPath = req.Url?.AbsolutePath ?? "/";

            try
            {
                // ==========================================================
                // GET / HEAD (Safe Read-Only Methods)
                // ==========================================================
                if (req.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase) ||
                    req.HttpMethod.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
                {
                    if (rawPath.Equals("/api/status", StringComparison.OrdinalIgnoreCase))
                    {
                        DateTime dbMtime = File.Exists(DatabasePath) ? File.GetLastWriteTimeUtc(DatabasePath) : DateTime.MinValue;
                        int banksCount = 0;
                        if (!string.IsNullOrEmpty(ProPresenterDir))
                        {
                            string libBanks = Path.Combine(ProPresenterDir, "Libraries", "Banks");
                            if (Directory.Exists(libBanks))
                            {
                                try { banksCount = Directory.GetFiles(libBanks, "*.pro").Length; }
                                catch (Exception ex) { Console.WriteLine($"[WARN] Banks scan error: {ex.Message}"); }
                            }
                        }

                        long dbSizeBytes = 0;
                        try
                        {
                            if (File.Exists(DatabasePath)) dbSizeBytes = new FileInfo(DatabasePath).Length;
                        }
                        catch (Exception ex) { Console.WriteLine($"[WARN] DB size read error: {ex.Message}"); }

                        var statusData = new
                        {
                            total_songs = Catalog.Count,
                            db_size_bytes = dbSizeBytes,
                            catalog_loaded_at = CatalogLoadedAt == DateTime.MinValue ? "" : CatalogLoadedAt.ToString("o"),
                            catalog_db_mtime = dbMtime == DateTime.MinValue ? "" : dbMtime.ToString("o"),
                            catalog_stale = dbMtime > CatalogLoadedAt,
                            catalog_version = CatalogVersion,
                            propresenter_dir = ProPresenterDir,
                            config_dir = ConfigDir,
                            banks_count = banksCount,
                            project_root = ProjectRoot,
                            db_path = DatabasePath,
                            app_version = AppVersion,
                            db_version = ReadLocalDbManifest()?.version ?? "",
                            protect_user_edits = ProtectUserEdits
                        };
                        SendJson(req, res, statusData);
                        return;
                    }

                    if (rawPath.Equals("/api/propresenter-backups", StringComparison.OrdinalIgnoreCase))
                    {
                        var backupItems = new List<object>();
                        if (!string.IsNullOrEmpty(ProPresenterDir))
                        {
                            foreach (string backupName in Program.ListProPresenterBackupNames(ProPresenterDir))
                            {
                                string manifestPath = Path.Combine(ProPresenterDir, "BanklycsBackups", backupName, "manifest.json");
                                string createdAt = "";
                                var fileStates = new List<object>();
                                try
                                {
                                    using JsonDocument mf = JsonDocument.Parse(File.ReadAllText(manifestPath));
                                    if (mf.RootElement.TryGetProperty("created_at", out JsonElement ca)) createdAt = ca.GetString() ?? "";
                                    if (mf.RootElement.TryGetProperty("files", out JsonElement fs) && fs.ValueKind == JsonValueKind.Array)
                                    {
                                        foreach (JsonElement f in fs.EnumerateArray())
                                        {
                                            fileStates.Add(new
                                            {
                                                path = f.TryGetProperty("path", out JsonElement fp) ? fp.GetString() ?? "" : "",
                                                state = f.TryGetProperty("state", out JsonElement fst) ? fst.GetString() ?? "" : ""
                                            });
                                        }
                                    }
                                }
                                catch (Exception mfEx)
                                {
                                    Console.WriteLine($"[WARN] Manifest backup {backupName} tidak terbaca: {mfEx.Message}");
                                }
                                backupItems.Add(new { name = backupName, created_at = createdAt, files = fileStates });
                            }
                        }
                        SendJson(req, res, new { backups = backupItems, propresenter_dir = ProPresenterDir ?? "" });
                        return;
                    }

                    if (rawPath.Equals("/api/settings", StringComparison.OrdinalIgnoreCase))
                    {
                        var settingsManifest = ReadLocalDbManifest();
                        SendJson(req, res, new
                        {
                            app_version = AppVersion,
                            db_version = settingsManifest?.version ?? "",
                            app_auto_check = AppAutoCheck,
                            db_auto_check = DbAutoCheck,
                            protect_user_edits = ProtectUserEdits
                        });
                        return;
                    }

                    if (rawPath.Equals("/api/update/app", StringComparison.OrdinalIgnoreCase))
                    {
                        var (latestTag, appAvailable, appError) = CheckLatestAppRelease();
                        SendJson(req, res, new
                        {
                            current = AppVersion,
                            latest = latestTag,
                            update_available = appAvailable,
                            url = "https://github.com/zzdevxx/banklycs/releases/latest",
                            portal_url = "https://zzdree.my.id/banklycs/#download",
                            error = appError
                        });
                        return;
                    }

                    if (rawPath.Equals("/api/update/db", StringComparison.OrdinalIgnoreCase))
                    {
                        var localManifest = ReadLocalDbManifest();
                        var remoteManifest = FetchRemoteDbManifest();
                        bool dbAvailable = false;
                        string dbError = "";
                        if (remoteManifest == null)
                        {
                            dbError = "Tidak dapat mengambil manifest database (offline?)";
                        }
                        else if (localManifest == null || string.IsNullOrEmpty(localManifest.version))
                        {
                            dbError = "Manifest database lokal tidak ditemukan";
                        }
                        else if (DateTime.TryParse(localManifest.version, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var localVersion) &&
                                 DateTime.TryParse(remoteManifest.version, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var remoteVersion))
                        {
                            dbAvailable = remoteVersion > localVersion;
                        }
                        else
                        {
                            dbError = "Format versi database tidak valid";
                        }

                        SendJson(req, res, new
                        {
                            current_version = localManifest?.version ?? "",
                            latest_version = remoteManifest?.version ?? "",
                            size = remoteManifest?.size ?? 0,
                            update_available = dbAvailable,
                            error = dbError
                        });
                        return;
                    }

                    if (rawPath.Equals("/api/themes", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureProPresenterBanklycsTheme();

                        var themeList = new List<object>();
                        var scannedThemeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                        if (!string.IsNullOrEmpty(ProPresenterDir))
                        {
                            string pThemes = Path.Combine(ProPresenterDir, "Themes");
                            if (Directory.Exists(pThemes))
                            {
                                try
                                {
                                    foreach (string tFile in Directory.EnumerateFiles(pThemes, "Theme", SearchOption.AllDirectories))
                                    {
                                        scannedThemeFiles.Add(tFile);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    Console.WriteLine($"[WARN] Theme scan error: {ex.Message}");
                                }
                            }
                        }

                        if (scannedThemeFiles.Count == 0)
                        {
                            string localTheme = ThemeTemplatePathFor(ProjectRoot);
                            if (File.Exists(localTheme))
                            {
                                scannedThemeFiles.Add(localTheme);
                            }
                        }

                        foreach (string tf in scannedThemeFiles)
                        {
                            try
                            {
                                byte[] bytes = File.ReadAllBytes(tf);
                                var doc = Template.Types.Document.Parser.ParseFrom(bytes);
                                string groupName = Path.GetFileName(Path.GetDirectoryName(tf) ?? "");
                                if (string.IsNullOrEmpty(groupName) || groupName.Equals("engine", StringComparison.OrdinalIgnoreCase))
                                {
                                    groupName = "Banklycs";
                                }

                                foreach (var slide in doc.Slides)
                                {
                                    themeList.Add(new
                                    {
                                        id = $"{groupName}:{slide.Name}",
                                        group = groupName,
                                        name = $"{groupName} • {slide.Name}",
                                        slide_name = slide.Name,
                                        file_path = tf,
                                        canvas = "1920 × 1080",
                                        lines = 2
                                    });
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[WARN] Gagal mengurai file tema {tf}: {ex.Message}");
                            }
                        }

                        var fontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                        // Per-user installs (double-click TTF -> "Install for me") live in
                        // %LOCALAPPDATA%\Microsoft\Windows\Fonts, not the system Fonts dir.
                        string userFontsDir = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                            "Microsoft", "Windows", "Fonts");
                        bool FileExistsInFonts(string name) =>
                            File.Exists(Path.Combine(fontsDir, name)) || File.Exists(Path.Combine(userFontsDir, name));

                        bool cmgInstalled = FileExistsInFonts("CMGSans-Bold.ttf");
                        bool timesNormalInstalled = FileExistsInFonts("Times New Normal Regular.ttf") ||
                                                    FileExistsInFonts("TimesNewNormal-Regular.ttf");
                        bool timesInstalled = File.Exists(Path.Combine(fontsDir, "times.ttf"));
                        bool arialInstalled = FileExistsInFonts("arial.ttf");

                        SendJson(req, res, new
                        {
                            active_theme = Program.ActiveSlideTemplateName,
                            cmg_font_installed = cmgInstalled,
                            times_font_installed = timesInstalled,
                            times_normal_installed = timesNormalInstalled,
                            arial_font_installed = arialInstalled,
                            themes = themeList,
                            propresenter_dir = ProPresenterDir
                        });
                        return;
                    }

                    if (rawPath.Equals("/api/songs", StringComparison.OrdinalIgnoreCase))
                    {
                        List<SongCatalogItem> snapshot;
                        lock (CatalogLock)
                        {
                            snapshot = Catalog;
                        }
                        string q = (req.QueryString["q"] ?? "").Trim().ToLowerInvariant();
                        string cat = (req.QueryString["category"] ?? "ALL").Trim().ToUpperInvariant();

                        // Clamp limit to prevent unbounded memory allocation
                        int limit = 100;
                        if (int.TryParse(req.QueryString["limit"], out int parsedLimit))
                        {
                            limit = Math.Clamp(parsedLimit, 1, 500);
                        }

                        string[] tokens = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                        List<SongCatalogItem> matched = new List<SongCatalogItem>(Math.Min(limit, 500));
                        int totalMatched = 0;

                        foreach (var item in snapshot)
                        {
                            if (cat != "ALL" && !item.category.Equals(cat, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }

                            if (tokens.Length > 0)
                            {
                                bool matchAll = true;
                                for (int i = 0; i < tokens.Length; i++)
                                {
                                    if (!item.search_index.Contains(tokens[i], StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchAll = false;
                                        break;
                                    }
                                }
                                if (!matchAll) continue;
                            }

                            totalMatched++;
                            if (matched.Count < limit)
                            {
                                matched.Add(item);
                            }
                        }

                        var result = new
                        {
                            count = matched.Count,
                            total_matched = totalMatched,
                            total_catalog = snapshot.Count,
                            songs = matched
                        };
                        SendJson(req, res, result);
                        return;
                    }

                    if (rawPath.Equals("/api/lyrics", StringComparison.OrdinalIgnoreCase))
                    {
                        string filename = (req.QueryString["file"] ?? "").Trim();
                        if (string.IsNullOrEmpty(filename))
                        {
                            SendProblem(req, res, 400, "Bad Request", "Parameter 'file' wajib disertakan.");
                            return;
                        }

                        string content = "";
                        string titleOnly = Path.GetFileNameWithoutExtension(filename);

                        if (File.Exists(DatabasePath))
                        {
                            try
                            {
                                string connStr = new SqliteConnectionStringBuilder
                                {
                                    DataSource = DatabasePath,
                                    Mode = SqliteOpenMode.ReadOnly
                                }.ToString();

                                using var conn = new SqliteConnection(connStr);
                                conn.Open();
                                using var cmd = conn.CreateCommand();
                                // Exact filename only: matching on title returned the wrong
                                // song for the 1,459 titles that exist in more than one hymnal.
                                cmd.CommandText = "SELECT filename, title, content FROM songs WHERE filename = @f LIMIT 1;";
                                cmd.Parameters.AddWithValue("@f", filename.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) ? filename : filename + ".txt");
                                using var reader = cmd.ExecuteReader();
                                if (reader.Read())
                                {
                                    filename = reader.GetString(0);
                                    titleOnly = reader.GetString(1);
                                    content = reader.GetString(2);
                                }
                            }
                            catch (Exception dbEx)
                            {
                                Console.WriteLine($"[WARN] Gagal membaca lirik dari SQLite: {dbEx.Message}");
                            }
                        }

                        // Secure filesystem fallback: strictly forbid path traversal
                        if (string.IsNullOrEmpty(content) && Directory.Exists(DatabaseDir))
                        {
                            try
                            {
                                string safeBase = SanitizeDiskFileName(Path.GetFileNameWithoutExtension(filename)) + ".txt";
                                string targetFile = Path.GetFullPath(Path.Combine(DatabaseDir, safeBase));
                                string dbDirFull = Path.GetFullPath(DatabaseDir);

                                if (IsUnder(targetFile, dbDirFull) && File.Exists(targetFile))
                                {
                                    content = File.ReadAllText(targetFile, Encoding.UTF8);
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[WARN] Fallback txt read error: {ex.Message}");
                            }
                        }

                        if (string.IsNullOrEmpty(content))
                        {
                            SendProblem(req, res, 404, "Not Found", "Lirik lagu tidak ditemukan dalam database.");
                            return;
                        }

                        // Single source of truth: pakai parser yang sama dengan
                        // compile-time (ParseLyricContent) supaya grouping, termasuk
                        // BAIT/REFF lagu Jawa, dan aturan 2 baris per slide selalu
                        // identik dengan .pro yang di-inject. Header di-uppercase
                        // karena web console menstyling berdasarkan "BLANK" exact.
                        List<LyricsGroup> groups = Program.ParseLyricContent(content, titleOnly)
                            .Select(g => new LyricsGroup
                            {
                                header = g.Name.ToUpperInvariant(),
                                slides = g.Slides
                            })
                            .ToList();

                        var lyricsData = new LyricsResponse
                        {
                            filename = filename,
                            title = titleOnly,
                            groups = groups,
                            raw = content
                        };

                        SendJson(req, res, lyricsData);
                        return;
                    }

                    // Guard: Block GET on mutating endpoints
                    if (rawPath.Equals("/api/banks/clean", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/banks/open", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/font/install", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/reload", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/themes/select", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/settings", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/update/db/apply", StringComparison.OrdinalIgnoreCase) ||
                        rawPath.Equals("/api/inject", StringComparison.OrdinalIgnoreCase))
                    {
                        SendProblem(req, res, 405, "Method Not Allowed", "Endpoint mutasi wajib dipanggil menggunakan HTTP POST.");
                        return;
                    }

                    // Serve static files from app directory
                    ServeStaticFile(req, res, rawPath);
                    return;
                }

                // ==========================================================
                // POST (State Mutating Endpoints)
                // ==========================================================
                if (req.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase))
                {
                    if (rawPath.Equals("/api/settings", StringComparison.OrdinalIgnoreCase))
                    {
                        string? settingsBody = ReadBodyWithLimit(req, 4_000);
                        if (settingsBody == null)
                        {
                            SendProblem(req, res, 413, "Payload Too Large", "Payload settings terlalu besar.");
                            return;
                        }
                        try
                        {
                            using var doc = JsonDocument.Parse(settingsBody);
                            if (doc.RootElement.TryGetProperty("app_auto_check", out var a)) AppAutoCheck = a.GetBoolean();
                            if (doc.RootElement.TryGetProperty("db_auto_check", out var b)) DbAutoCheck = b.GetBoolean();
                            if (doc.RootElement.TryGetProperty("protect_user_edits", out var c)) ProtectUserEdits = c.GetBoolean();
                            SaveAppConfig();
                        }
                        catch (Exception ex)
                        {
                            SendProblem(req, res, 400, "Bad Request", $"JSON settings tidak valid: {ex.Message}");
                            return;
                        }
                        SendJson(req, res, new
                        {
                            success = true,
                            app_auto_check = AppAutoCheck,
                            db_auto_check = DbAutoCheck,
                            protect_user_edits = ProtectUserEdits
                        });
                        return;
                    }

                    if (rawPath.Equals("/api/update/db/apply", StringComparison.OrdinalIgnoreCase))
                    {
                        var remoteManifest = FetchRemoteDbManifest();
                        if (remoteManifest == null || string.IsNullOrEmpty(remoteManifest.url))
                        {
                            SendProblem(req, res, 502, "Bad Gateway", "Manifest database tidak dapat diambil (offline?).");
                            return;
                        }

                        // The download URL comes from a remote JSON document, so it must be
                        // pinned to this project's GitHub release path. Otherwise a tampered
                        // manifest could point the updater at an arbitrary host.
                        const string AllowedPrefix = "https://github.com/zzdevxx/banklycs/releases/download/";
                        if (!remoteManifest.url.StartsWith(AllowedPrefix, StringComparison.OrdinalIgnoreCase))
                        {
                            SendProblem(req, res, 502, "Untrusted Source", "URL database di manifest tidak berasal dari rilis resmi Banklycs.");
                            return;
                        }

                        var localManifest = ReadLocalDbManifest();
                        if (localManifest != null
                            && DateTime.TryParse(localManifest.version, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var localVersion)
                            && DateTime.TryParse(remoteManifest.version, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var remoteVersion)
                            && remoteVersion <= localVersion)
                        {
                            SendProblem(req, res, 409, "Already Current", "Database lokal sudah versi terbaru atau lebih baru.");
                            return;
                        }

                        string tempDb = DatabasePath + ".update-tmp";
                        try
                        {
                            using (var downloadReq = new HttpRequestMessage(HttpMethod.Get, remoteManifest.url))
                            {
                                downloadReq.Headers.UserAgent.ParseAdd("Banklycs-Engine");
                                using var downloadRes = UpdateHttp.SendAsync(downloadReq).GetAwaiter().GetResult();
                                downloadRes.EnsureSuccessStatusCode();
                                // Redirects must not downgrade the pinned HTTPS source to plain HTTP.
                                Uri? finalUri = downloadRes.RequestMessage?.RequestUri;
                                if (finalUri == null || finalUri.Scheme != Uri.UriSchemeHttps)
                                {
                                    throw new InvalidOperationException("Unduhan dialihkan ke skema non-HTTPS.");
                                }
                                using var stream = downloadRes.Content.ReadAsStreamAsync().GetAwaiter().GetResult();
                                using var file = new FileStream(tempDb, FileMode.Create, FileAccess.Write, FileShare.None);
                                stream.CopyTo(file);
                            }

                            long downloadedBytes = new FileInfo(tempDb).Length;
                            if (remoteManifest.size > 0 && downloadedBytes != remoteManifest.size)
                            {
                                File.Delete(tempDb);
                                SendProblem(req, res, 502, "Size Mismatch", $"Ukuran unduhan {downloadedBytes} byte tidak sama dengan manifest {remoteManifest.size} byte. Unduhan dibatalkan.");
                                return;
                            }

                            string actualHash = Sha256File(tempDb);
                            if (!string.Equals(actualHash, remoteManifest.sha256, StringComparison.OrdinalIgnoreCase))
                            {
                                File.Delete(tempDb);
                                SendProblem(req, res, 502, "Checksum Mismatch", "File database yang diunduh gagal verifikasi SHA-256. Unduhan dibatalkan, database lama tetap utuh.");
                                return;
                            }

                            // Open the candidate before touching the live file. A truncated or
                            // foreign SQLite file must fail here, not after the swap.
                            long candidateSongs = 0;
                            string candidateCheck;
                            using (var checkConn = new SqliteConnection(new SqliteConnectionStringBuilder
                            {
                                DataSource = tempDb,
                                Mode = SqliteOpenMode.ReadOnly
                            }.ToString()))
                            {
                                checkConn.Open();
                                using var checkCmd = checkConn.CreateCommand();
                                checkCmd.CommandText = "PRAGMA quick_check;";
                                candidateCheck = Convert.ToString(checkCmd.ExecuteScalar()) ?? "";
                                checkCmd.CommandText = "SELECT COUNT(*) FROM songs;";
                                candidateSongs = Convert.ToInt64(checkCmd.ExecuteScalar());
                            }
                            if (!string.Equals(candidateCheck, "ok", StringComparison.OrdinalIgnoreCase) || candidateSongs <= 0)
                            {
                                File.Delete(tempDb);
                                SendProblem(req, res, 502, "Invalid Database", "File database yang diunduh tidak lolos pemeriksaan SQLite. Database lama tetap utuh.");
                                return;
                            }

                            // Atomic swap: keep a one-step-back backup, replace the DB,
                            // then mirror the remote manifest locally as the new version record.
                            // InjectLock menutup race dengan inject yang sedang membaca DB.
                            lock (InjectLock)
                            {
                                // Release pooled Windows file handles before overwriting banklycs.db.
                                SqliteConnection.ClearAllPools();
                                string backup = DatabasePath + ".bak";
                                if (File.Exists(DatabasePath)) File.Copy(DatabasePath, backup, overwrite: true);
                                File.Move(tempDb, DatabasePath, overwrite: true);
                                try { File.Delete(DatabasePath + "-wal"); }
                                catch (Exception walEx) { Console.WriteLine($"[WARN] Gagal menghapus WAL lama: {walEx.Message}"); }
                                try { File.Delete(DatabasePath + "-shm"); }
                                catch (Exception shmEx) { Console.WriteLine($"[WARN] Gagal menghapus SHM lama: {shmEx.Message}"); }
                                Program.WriteAllTextAtomic(DbManifestLocalPath,
                                    JsonSerializer.Serialize(remoteManifest, new JsonSerializerOptions { WriteIndented = true }));

                                LoadCatalog();
                                if (Catalog.Count == 0)
                                {
                                    // Roll back: an empty catalog means the new file is unusable
                                    // even though SQLite accepted it.
                                    if (File.Exists(backup)) File.Copy(backup, DatabasePath, overwrite: true);
                                    LoadCatalog();
                                    throw new InvalidOperationException("Database baru tidak berisi lagu; database lama dipulihkan.");
                                }
                            }

                            SendJson(req, res, new
                            {
                                success = true,
                                db_version = remoteManifest.version,
                                total_songs = Catalog.Count
                            });
                        }
                        catch (Exception ex)
                        {
                            try { File.Delete(tempDb); }
                            catch (Exception cleanupEx) { Console.WriteLine($"[WARN] Gagal membersihkan file unduhan: {cleanupEx.Message}"); }
                            SendProblem(req, res, 500, "Update Failed", $"Gagal memperbarui database: {ex.Message}");
                        }
                        return;
                    }

                    if (rawPath.Equals("/api/reload", StringComparison.OrdinalIgnoreCase))
                    {
                        LoadCatalog();
                        var reloadData = new
                        {
                            total_songs = Catalog.Count,
                            catalog_loaded_at = CatalogLoadedAt == DateTime.MinValue ? "" : CatalogLoadedAt.ToString("o"),
                            catalog_version = CatalogVersion
                        };
                        SendJson(req, res, reloadData);
                        return;
                    }

                    if (rawPath.Equals("/api/font/install", StringComparison.OrdinalIgnoreCase))
                    {
                        string fontPath = FontPathFor(ProjectRoot);
                        bool launched = false;
                        if (File.Exists(fontPath))
                        {
                            try
                            {
                                Process.Start(new ProcessStartInfo
                                {
                                    FileName = fontPath,
                                    UseShellExecute = true
                                });
                                launched = true;
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[WARN] Font launch error: {ex.Message}");
                            }
                        }
                        SendJson(req, res, new { success = launched, font_path = fontPath });
                        return;
                    }

                    if (rawPath.Equals("/api/banks/open", StringComparison.OrdinalIgnoreCase))
                    {
                        bool opened = false;
                        if (!string.IsNullOrEmpty(ProPresenterDir))
                        {
                            string libBanks = Path.Combine(ProPresenterDir, "Libraries", "Banks");
                            if (Directory.Exists(libBanks))
                            {
                                try
                                {
                                    Process.Start(new ProcessStartInfo
                                    {
                                        FileName = libBanks,
                                        UseShellExecute = true
                                    });
                                    opened = true;
                                }
                                catch (Exception ex)
                                {
                                    Console.WriteLine($"[WARN] Banks open error: {ex.Message}");
                                }
                            }
                        }
                        SendJson(req, res, new { success = opened });
                        return;
                    }

                    if (rawPath.Equals("/api/banks/clean", StringComparison.OrdinalIgnoreCase))
                    {
                        // Destructive and irreversible. A same-origin-only CSRF token keeps
                        // another localhost page from wiping the operator's library.
                        if (!string.Equals(req.Headers["X-Banklycs-Confirm"], "clean-banks", StringComparison.Ordinal))
                        {
                            SendProblem(req, res, 428, "Precondition Required", "Header X-Banklycs-Confirm: clean-banks wajib disertakan.");
                            return;
                        }

                        lock (InjectLock)
                        {
                            int deleted = 0;
                            int clearedPlaylists = 0;
                            if (!string.IsNullOrEmpty(ProPresenterDir))
                            {
                                string libBanks = Path.Combine(ProPresenterDir, "Libraries", "Banks");
                                if (Directory.Exists(libBanks))
                                {
                                    foreach (string f in Directory.GetFiles(libBanks, "*.pro"))
                                    {
                                        try { File.Delete(f); deleted++; }
                                        catch (Exception ex) { Console.WriteLine($"[WARN] Delete .pro error: {ex.Message}"); }
                                    }
                                }
                                string playlistDoc = Path.Combine(ProPresenterDir, "Playlists", "Library");
                                if (File.Exists(playlistDoc))
                                {
                                    try
                                    {
                                        byte[] bytes = File.ReadAllBytes(playlistDoc);
                                        var doc = PlaylistDocument.Parser.ParseFrom(bytes);
                                        if (doc.RootNode?.Playlists?.Playlists != null)
                                        {
                                            clearedPlaylists = doc.RootNode.Playlists.Playlists.Count;
                                            doc.RootNode.Playlists.Playlists.Clear();
                                            // ProPresenter may hold this file open; a partial in-place
                                            // write would corrupt the whole playlist document.
                                            Program.WriteAllBytesAtomic(playlistDoc, doc.ToByteArray());
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        Console.WriteLine($"[WARN] Reset playlist error: {ex.Message}");
                                    }
                                }
                            }

                            SendJson(req, res, new
                            {
                                success = true,
                                deleted_songs = deleted,
                                cleared_playlists = clearedPlaylists,
                                message = $"Bersih: {deleted} presentasi dihapus dari Banks, {clearedPlaylists} playlist direset."
                            });
                            return;
                        }
                    }

                    if (rawPath.Equals("/api/themes/select", StringComparison.OrdinalIgnoreCase))
                    {
                        string? body = ReadBodyWithLimit(req, 100_000);
                        if (body == null)
                        {
                            SendProblem(req, res, 413, "Payload Too Large", "Ukuran payload melebihi batas 100KB.");
                            return;
                        }

                        try
                        {
                            using var jsonDoc = JsonDocument.Parse(body);
                            if (jsonDoc.RootElement.TryGetProperty("slide_name", out var prop))
                            {
                                string chosen = prop.GetString() ?? "";
                                if (!string.IsNullOrWhiteSpace(chosen))
                                {
                                    Program.ActiveSlideTemplateName = chosen.Trim();
                                    Program.ResetThemeCache();
                                    SaveAppConfig();
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[WARN] Gagal parse JSON tema: {ex.Message}");
                        }

                        SendJson(req, res, new { success = true, active_theme = Program.ActiveSlideTemplateName });
                        return;
                    }

                    if (rawPath.Equals("/api/playlist/delete", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.Equals(req.Headers["X-Banklycs-Inject"], "1", StringComparison.Ordinal))
                        {
                            SendProblem(req, res, 428, "Precondition Required", "Header X-Banklycs-Inject: 1 wajib disertakan.");
                            return;
                        }

                        string? delBody = ReadBodyWithLimit(req, 10_000);
                        if (delBody == null)
                        {
                            SendProblem(req, res, 413, "Payload Too Large", "Ukuran payload melebihi batas.");
                            return;
                        }

                        PlaylistDeleteRequest? delReq = null;
                        try
                        {
                            delReq = JsonSerializer.Deserialize<PlaylistDeleteRequest>(delBody,
                                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                        }
                        catch (Exception delEx)
                        {
                            Console.WriteLine($"[WARN] Gagal deserialize request hapus playlist: {delEx.Message}");
                        }

                        if (delReq == null || string.IsNullOrWhiteSpace(delReq.name))
                        {
                            SendProblem(req, res, 400, "Bad Request", "Field 'name' wajib diisi.");
                            return;
                        }

                        if (string.IsNullOrEmpty(ProPresenterDir) || !Directory.Exists(ProPresenterDir))
                        {
                            SendProblem(req, res, 500, "ProPresenter Not Found", "Folder ProPresenter tidak ditemukan.");
                            return;
                        }

                        string playlistDocPath = Path.Combine(ProPresenterDir, "Playlists", "Library");
                        bool deleted = Program.DeletePlaylist(playlistDocPath, delReq.name.Trim());
                        SendJson(req, res, new
                        {
                            success = deleted,
                            playlist = delReq.name.Trim(),
                            message = deleted
                                ? $"Playlist '{delReq.name.Trim()}' dihapus."
                                : $"Playlist '{delReq.name.Trim()}' tidak ditemukan."
                        }, deleted ? 200 : 404);
                        return;
                    }

                    if (rawPath.Equals("/api/propresenter-backups/restore", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.Equals(req.Headers["X-Banklycs-Inject"], "1", StringComparison.Ordinal))
                        {
                            SendProblem(req, res, 428, "Precondition Required", "Header X-Banklycs-Inject: 1 wajib disertakan.");
                            return;
                        }

                        string? restoreBody = ReadBodyWithLimit(req, 10_000);
                        if (restoreBody == null)
                        {
                            SendProblem(req, res, 413, "Payload Too Large", "Ukuran payload melebihi batas.");
                            return;
                        }

                        string restoreName = "";
                        try
                        {
                            using JsonDocument reqDoc = JsonDocument.Parse(restoreBody);
                            if (reqDoc.RootElement.TryGetProperty("name", out JsonElement nameEl)) restoreName = nameEl.GetString() ?? "";
                        }
                        catch (Exception parseEx)
                        {
                            Console.WriteLine($"[WARN] Gagal deserialize request restore backup: {parseEx.Message}");
                        }

                        if (string.IsNullOrWhiteSpace(restoreName))
                        {
                            SendProblem(req, res, 400, "Bad Request", "Field 'name' wajib diisi.");
                            return;
                        }
                        restoreName = restoreName.Trim();
                        if (restoreName != Path.GetFileName(restoreName))
                        {
                            SendProblem(req, res, 400, "Bad Request", "Nama backup tidak valid.");
                            return;
                        }

                        if (string.IsNullOrEmpty(ProPresenterDir) || !Directory.Exists(ProPresenterDir))
                        {
                            SendProblem(req, res, 500, "ProPresenter Not Found", "Folder ProPresenter tidak ditemukan.");
                            return;
                        }

                        lock (InjectLock)
                        {
                            // Snapshot the current state first (always a fresh
                            // folder) so this restore can itself be undone.
                            Program.BackupProPresenterMetadata(ProPresenterDir, forceNew: true);
                            if (!Program.RestoreProPresenterBackup(ProPresenterDir, restoreName, out string restoreMsg))
                            {
                                SendProblem(req, res, 404, "Backup Not Found", restoreMsg);
                                return;
                            }
                            SendJson(req, res, new { success = true, name = restoreName, message = restoreMsg });
                            return;
                        }
                    }

                    if (rawPath.Equals("/api/inject", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!string.Equals(req.Headers["X-Banklycs-Inject"], "1", StringComparison.Ordinal))
                        {
                            SendProblem(req, res, 428, "Precondition Required", "Header X-Banklycs-Inject: 1 wajib disertakan.");
                            return;
                        }

                        string? body = ReadBodyWithLimit(req, 1_000_000);
                        if (body == null)
                        {
                            SendProblem(req, res, 413, "Payload Too Large", "Ukuran payload melebihi batas 1MB.");
                            return;
                        }

                        InjectRequest? data = null;
                        try
                        {
                            data = JsonSerializer.Deserialize<InjectRequest>(body, new JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            });
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[WARN] Gagal deserialize request inject: {ex.Message}");
                        }

                        if (data == null || data.songs == null || data.songs.Count == 0)
                        {
                            SendProblem(req, res, 400, "Bad Request", "Daftar lagu kosong atau JSON tidak valid.");
                            return;
                        }

                        if (string.IsNullOrEmpty(ProPresenterDir) || !Directory.Exists(ProPresenterDir))
                        {
                            SendProblem(req, res, 500, "ProPresenter Not Found", "Folder ProPresenter tidak ditemukan di sistem.");
                            return;
                        }

                        string libBanks = Path.GetFullPath(Path.Combine(ProPresenterDir, "Libraries", "Banks"));
                        Directory.CreateDirectory(libBanks);

                        // Validate raw input against path traversal before filename sanitization
                        foreach (string raw in data.songs)
                        {
                            string rawTrim = (raw ?? string.Empty).Trim();
                            if (string.IsNullOrEmpty(rawTrim)
                                || rawTrim.Contains("..", StringComparison.Ordinal)
                                || rawTrim.Contains('/', StringComparison.Ordinal)
                                || rawTrim.Contains('\\', StringComparison.Ordinal)
                                || Path.IsPathRooted(rawTrim))
                            {
                                SendProblem(req, res, 400, "Invalid Song Name", $"Nama lagu tidak valid: {raw}");
                                return;
                            }

                            string probe = rawTrim;
                            if (probe.EndsWith(".pro", StringComparison.OrdinalIgnoreCase))
                                probe = probe.Substring(0, probe.Length - 4);
                            else if (probe.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                                probe = probe.Substring(0, probe.Length - 4);

                            string safeProbe = SanitizeDiskFileName(probe);
                            try
                            {
                                string target = Path.GetFullPath(Path.Combine(libBanks, safeProbe + ".pro"));
                                if (!IsUnder(target, libBanks))
                                {
                                    SendProblem(req, res, 400, "Invalid Song Name", $"Nama lagu tidak valid: {raw}");
                                    return;
                                }
                            }
                            catch (Exception pathEx)
                            {
                                Console.WriteLine($"[WARN] Nama lagu tidak dapat diresolusi ({raw}): {pathEx.Message}");
                                SendProblem(req, res, 400, "Invalid Song Name", $"Nama lagu tidak valid: {raw}");
                                return;
                            }
                        }

                        lock (InjectLock)
                        {
                            int compiledCount = 0;
                            List<string> missingFiles = new List<string>();
                            List<string> skippedModified = new List<string>();
                            var compiledThisRun = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                            var playlistEligible = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                            // Restore point before any file in the ProPresenter
                            // profile is touched (song files, library
                            // metadata, playlist). The writers below reuse a
                            // backup younger than 60 seconds instead of
                            // creating duplicates during this same inject.
                            Program.BackupProPresenterMetadata(ProPresenterDir);

                            SqliteConnection? dbConn = null;
                            if (File.Exists(DatabasePath))
                            {
                                try
                                {
                                    string connStr = new SqliteConnectionStringBuilder
                                    {
                                        DataSource = DatabasePath,
                                        Mode = SqliteOpenMode.ReadOnly
                                    }.ToString();
                                    dbConn = new SqliteConnection(connStr);
                                    dbConn.Open();
                                }
                                catch (Exception dbEx)
                                {
                                    Console.WriteLine($"[WARN] Gagal membuka banklycs.db untuk inject on-demand: {dbEx.Message}");
                                }
                            }

                            try
                            {
                                foreach (string s in data.songs)
                                {
                                    string cleanName = s.Trim();
                                    if (cleanName.EndsWith(".pro", StringComparison.OrdinalIgnoreCase))
                                    {
                                        cleanName = cleanName.Substring(0, cleanName.Length - 4);
                                    }
                                    else if (cleanName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                                    {
                                        cleanName = cleanName.Substring(0, cleanName.Length - 4);
                                    }

                                    string safeBaseName = SanitizeDiskFileName(cleanName);
                                    string proFileName = safeBaseName + ".pro";
                                    string dstFile = Path.Combine(libBanks, proFileName);

                                    // Protection: never silently overwrite a .pro file the
                                    // operator edited inside ProPresenter. A file counts as
                                    // "ours" only when its bytes still match what we injected
                                    // last time; anything else is treated as a user edit.
                                    if (ProtectUserEdits && File.Exists(dstFile))
                                    {
                                        string currentHash = Sha256File(dstFile);
                                        InjectState.TryGetValue(proFileName, out string? injectedHash);
                                        if (injectedHash == null || !injectedHash.Equals(currentHash, StringComparison.OrdinalIgnoreCase))
                                        {
                                            skippedModified.Add(proFileName);
                                            // The edited file still exists in the library, so it
                                            // stays playlist-eligible, just not overwritten.
                                            playlistEligible.Add(proFileName);
                                            continue;
                                        }
                                    }

                                    // Rolling .bak next to the library file: when this inject overwrites a
                                    // .pro that is already in Banks, the previous bytes
                                    // stay recoverable by renaming the .bak back.
                                    if (File.Exists(dstFile))
                                    {
                                        try { File.Copy(dstFile, dstFile + ".bak", overwrite: true); }
                                        catch (Exception bakEx) { Console.WriteLine($"[WARN] Gagal membuat .bak {proFileName}: {bakEx.Message}"); }
                                    }

                                    bool compiled = false;
                                    string songTitle = cleanName;
                                    string songContent = "";

                                    // Konten inline dari payload menang atas bank: dipakai
                                    // untuk varian terpotong dan lagu di luar katalog.
                                    if (data.contents != null)
                                    {
                                        // The song name is stripped of ".txt"/".pro" above, but
                                        // callers send inline content keyed by the original catalog
                                        // name. Accept both exact forms; never fuzzy-match titles.
                                        string[] contentKeys =
                                        {
                                            cleanName, cleanName + ".txt", cleanName + ".pro",
                                            safeBaseName, safeBaseName + ".txt", safeBaseName + ".pro"
                                        };
                                        foreach (string contentKey in contentKeys)
                                        {
                                            if (data.contents.TryGetValue(contentKey, out string? inline)
                                                && !string.IsNullOrWhiteSpace(inline))
                                            {
                                                songContent = inline;
                                                break;
                                            }
                                        }
                                    }

                                    if (string.IsNullOrEmpty(songContent) && dbConn != null)
                                    {
                                        using var cmd = dbConn.CreateCommand();
                                        // The exact catalog filename wins; the sanitized form is
                                        // only a legacy fallback, never a silent override.
                                        cmd.CommandText = "SELECT title, content, filename FROM songs WHERE filename = @f OR filename = @safeF ORDER BY (filename = @f) DESC, id LIMIT 1;";
                                        cmd.Parameters.AddWithValue("@f", cleanName + ".txt");
                                        cmd.Parameters.AddWithValue("@safeF", safeBaseName + ".txt");
                                        using var r = cmd.ExecuteReader();
                                        if (r.Read())
                                        {
                                            songTitle = r.GetString(0);
                                            songContent = r.GetString(1);
                                        }
                                    }

                                    if (!string.IsNullOrEmpty(songContent))
                                    {
                                        compiled = Program.CompileAndSaveSong(songTitle, songContent, dstFile, ProjectRoot, ProPresenterDir, ResolveStyle(data.styles, cleanName));
                                    }
                                    else
                                    {
                                        // Fallback: check loose txt file with path traversal guard
                                        try
                                        {
                                            string txtFile = Path.GetFullPath(Path.Combine(DatabaseDir, safeBaseName + ".txt"));
                                            string dbDirFull = Path.GetFullPath(DatabaseDir);
                                            if (IsUnder(txtFile, dbDirFull) && File.Exists(txtFile))
                                            {
                                                songContent = File.ReadAllText(txtFile, Encoding.UTF8);
                                                compiled = Program.CompileAndSaveSong(songTitle, songContent, dstFile, ProjectRoot, ProPresenterDir, ResolveStyle(data.styles, cleanName));
                                            }
                                            else
                                            {
                                                string srcPro = Path.Combine(ProDir, proFileName);
                                                if (File.Exists(srcPro))
                                                {
                                                    Program.WriteAllBytesAtomic(dstFile, File.ReadAllBytes(srcPro));
                                                    compiled = true;
                                                }
                                            }
                                        }
                                        catch (Exception ex)
                                        {
                                            Console.WriteLine($"[WARN] Fallback compile error: {ex.Message}");
                                        }
                                    }

                                    if (compiled && File.Exists(dstFile))
                                    {
                                        compiledCount++;
                                        compiledThisRun.Add(proFileName);
                                        InjectState[proFileName] = Sha256File(dstFile);
                                    }
                                    else
                                    {
                                        missingFiles.Add(proFileName);
                                    }
                                }
                            }
                            finally
                            {
                                dbConn?.Dispose();
                            }

                            SaveInjectState();

                            // IN-PROCESS ATOMIC CALL TO CREATE PLAYLIST
                            // Register only songs compiled/verified in this exact execution
                            string playlistDocPath = Path.Combine(ProPresenterDir, "Playlists", "Library");
                            List<string> songNamesForPlaylist = new List<string>();
                            foreach (string s in data.songs)
                            {
                                string c = s.Trim();
                                if (c.EndsWith(".pro", StringComparison.OrdinalIgnoreCase))
                                    c = c.Substring(0, c.Length - 4);
                                else if (c.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                                    c = c.Substring(0, c.Length - 4);
                                string safeC = SanitizeDiskFileName(c) + ".pro";
                                if (compiledThisRun.Contains(safeC) || playlistEligible.Contains(safeC))
                                {
                                    songNamesForPlaylist.Add(safeC);
                                }
                            }

                            // Mode compile-only: tanpa "name" di payload, lagu cukup
                            // dikompilasi ke library tanpa membuat/mengganti playlist.
                            if (songNamesForPlaylist.Count > 0 && !string.IsNullOrWhiteSpace(data.name))
                            {
                                // Re-assert registration at inject time too: ProPresenter may
                                // have overwritten metadata since startup on a running profile.
                                Program.EnsureLibrariesRegistered(ProPresenterDir);
                                Program.CreatePlaylistDirect(playlistDocPath, data.name, songNamesForPlaylist, libBanks);
                            }

                            string targetLabel = string.IsNullOrWhiteSpace(data.name)
                                ? "(compile-only, tanpa playlist)"
                                : $"'{data.name}'";
                            string outputMsg = $"[OK] Playlist {targetLabel}: {compiledCount} dari {data.songs.Count} lagu dikompilasi";
                            if (skippedModified.Count > 0)
                                outputMsg += $", {skippedModified.Count} dilewati (sudah diedit di ProPresenter)";
                            if (missingFiles.Count > 0)
                                outputMsg += $", {missingFiles.Count} gagal";
                            outputMsg += ".";

                            var injectResult = new
                            {
                                success = missingFiles.Count == 0,
                                partial = missingFiles.Count > 0 && compiledCount > 0,
                                playlist = data.name,
                                songs_count = data.songs.Count,
                                compiled_to_library = compiledCount,
                                skipped_modified = skippedModified,
                                skipped_count = skippedModified.Count,
                                missing_in_pro = missingFiles,
                                engine_output = outputMsg
                            };

                            SendJson(req, res, injectResult, missingFiles.Count == data.songs.Count ? 500 : 200);
                            return;
                        }
                    }
                }

                SendProblem(req, res, 404, "Not Found", "Endpoint tidak ditemukan.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Handler error: {ex.Message}");
                try
                {
                    SendProblem(req, res, 500, "Internal Server Error", "Terjadi kesalahan internal pada server.");
                }
                catch (Exception resEx)
                {
                    // Client sudah putus koneksi; tidak ada lagi yang bisa dilaporkan.
                    Console.WriteLine($"[WARN] Gagal mengirim 500: {resEx.Message}");
                }
            }
        }

        private static void ServeStaticFile(HttpListenerRequest req, HttpListenerResponse res, string urlPath)
        {
            string relPath = urlPath.TrimStart('/');
            if (string.IsNullOrEmpty(relPath)) relPath = "index.html";

            // Sanitize against directory traversal
            relPath = relPath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(AppDir, relPath));
            string appDirFull = Path.GetFullPath(AppDir);

            if (!IsUnder(fullPath, appDirFull) || !File.Exists(fullPath))
            {
                SendProblem(req, res, 404, "File Not Found", "Berkas tidak ditemukan.");
                return;
            }

            string ext = Path.GetExtension(fullPath).ToLowerInvariant();
            string contentType = ext switch
            {
                ".html" or ".htm" => "text/html; charset=utf-8",
                ".css" => "text/css; charset=utf-8",
                ".js" => "application/javascript; charset=utf-8",
                ".json" => "application/json; charset=utf-8",
                ".png" => "image/png",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".svg" => "image/svg+xml",
                ".ico" => "image/x-icon",
                ".ttf" => "font/ttf",
                _ => "application/octet-stream"
            };

            byte[] bytes = File.ReadAllBytes(fullPath);
            res.ContentType = contentType;
            res.ContentLength64 = bytes.Length;
            res.StatusCode = 200;
            // Local console: no framing, no MIME sniffing, no remote origins.
            // Inline styles stay allowed for the --pro-scale custom property;
            // the favicon is a data: SVG.
            res.Headers.Add("X-Content-Type-Options", "nosniff");
            res.Headers.Add("X-Frame-Options", "DENY");
            res.Headers.Add("Referrer-Policy", "no-referrer");
            res.Headers.Add("Content-Security-Policy", "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'; font-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'");

            if (!req.HttpMethod.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
            {
                res.OutputStream.Write(bytes, 0, bytes.Length);
            }
            res.Close();
        }

        private static void SendJson(HttpListenerRequest req, HttpListenerResponse res, object data, int statusCode = 200, string contentType = "application/json; charset=utf-8")
        {
            string json = JsonSerializer.Serialize(data, new JsonSerializerOptions
            {
                WriteIndented = false
            });
            byte[] bytes = Encoding.UTF8.GetBytes(json);

            res.ContentType = contentType;
            res.ContentLength64 = bytes.Length;
            res.StatusCode = statusCode;
            // API payloads are never sniffed as HTML and never cached by intermediaries.
            res.Headers.Add("X-Content-Type-Options", "nosniff");
            res.Headers.Add("Cache-Control", "no-store");

            if (!req.HttpMethod.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
            {
                res.OutputStream.Write(bytes, 0, bytes.Length);
            }
            res.Close();
        }
    }
}
