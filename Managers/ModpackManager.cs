// Copyright (C) 2026 Raytolfas
// This file is part of Raytolfas Launcher.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CmlLib.Core;
using CmlLib.Core.Installer.Forge;
using CmlLib.Core.ModLoaders.FabricMC;

namespace RaytolfasLauncher
{
    public class ModpackInfo
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("gameVersion")]
        public string GameVersion { get; set; } = "1.20.1";

        [JsonPropertyName("loader")]
        public string Loader { get; set; } = "Fabric";

        [JsonPropertyName("loaderVersion")]
        public string LoaderVersion { get; set; } = "";

        [JsonPropertyName("created")]
        public DateTime Created { get; set; } = DateTime.UtcNow;

        [JsonPropertyName("iconPath")]
        public string? IconPath { get; set; }

        [JsonIgnore]
        public string RootPath { get; set; } = "";

        [JsonIgnore]
        public Bitmap? IconBitmap
        {
            get
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(IconPath) && File.Exists(IconPath))
                        return new Bitmap(IconPath);
                    string fallback = Path.Combine(RootPath, "icon.png");
                    if (!string.IsNullOrWhiteSpace(RootPath) && File.Exists(fallback))
                        return new Bitmap(fallback);
                }
                catch { }
                return null;
            }
        }

        [JsonIgnore]
        public bool HasCustomIcon => IconBitmap != null;

        [JsonIgnore]
        public string VersionPath { get; set; } = "";

        [JsonIgnore]
        public string ModsPath => Path.Combine(RootPath, "mods");

        [JsonIgnore]
        public string ResourcepacksPath => Path.Combine(RootPath, "resourcepacks");

        [JsonIgnore]
        public string ShaderpacksPath => Path.Combine(RootPath, "shaderpacks");

        [JsonIgnore]
        public int ModsCount
        {
            get
            {
                try
                {
                    return Directory.Exists(ModsPath)
                        ? Directory.GetFiles(ModsPath).Count(f => f.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase))
                        : 0;
                }
                catch { return 0; }
            }
        }

        [JsonIgnore]
        public int ResourcepacksCount
        {
            get
            {
                try
                {
                    return Directory.Exists(ResourcepacksPath)
                        ? Directory.GetFileSystemEntries(ResourcepacksPath).Length
                        : 0;
                }
                catch { return 0; }
            }
        }

        [JsonIgnore]
        public int ShaderpacksCount
        {
            get
            {
                try
                {
                    return Directory.Exists(ShaderpacksPath)
                        ? Directory.GetFileSystemEntries(ShaderpacksPath).Length
                        : 0;
                }
                catch { return 0; }
            }
        }

        [JsonIgnore]
        public string Subtitle => $"{GameVersion} • {Loader} ({string.Format(LocalizationManager.Get("modpacks.mods_count", CurrentDisplayLanguage), ModsCount)})";

        public static string? CurrentDisplayLanguage { get; set; }

        [JsonIgnore]
        public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
    }

    public class ModpackFileItem
    {
        public string FileName { get; set; } = "";
        public string FullPath { get; set; } = "";
        public string Category { get; set; } = "mods";
        public string FileSizeFormatted { get; set; } = "";
        public bool IsEnabled { get; set; } = true;
        public string DisplayName => FileName.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase)
            ? FileName[..^9]
            : FileName;
        public string StatusText => IsEnabled ? Category : $"{Category} (откл.)";
    }


    public static class ModpackManager
    {
        private static readonly JsonSerializerOptions jsonOptions = new()
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = true
        };

        public static string SanitizeFolderName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sanitized = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray()).Trim();
            return string.IsNullOrWhiteSpace(sanitized) ? "Modpack_" + DateTime.Now.Ticks : sanitized;
        }

        public static string GetModpacksFolder(string minecraftPath)
        {
            string path = Path.Combine(minecraftPath, "modpacks");
            Directory.CreateDirectory(path);
            return path;
        }

        public static List<ModpackInfo> GetModpacks(string minecraftPath)
        {
            var list = new List<ModpackInfo>();
            string modpacksFolder = GetModpacksFolder(minecraftPath);

            try
            {
                foreach (string dir in Directory.GetDirectories(modpacksFolder))
                {
                    string id = Path.GetFileName(dir);
                    string metaPath = Path.Combine(dir, "modpack.json");
                    ModpackInfo? info = null;

                    if (File.Exists(metaPath))
                    {
                        try
                        {
                            string json = File.ReadAllText(metaPath);
                            info = JsonSerializer.Deserialize<ModpackInfo>(json, jsonOptions);
                        }
                        catch { }
                    }

                    if (info == null)
                    {
                        info = new ModpackInfo
                        {
                            Id = id,
                            Name = id,
                            GameVersion = "1.20.1",
                            Loader = "Fabric",
                            Created = Directory.GetCreationTimeUtc(dir)
                        };
                    }

                    info.Id = id;
                    info.RootPath = dir;
                    info.VersionPath = Path.Combine(minecraftPath, "versions", id);
                    list.Add(info);
                }
            }
            catch { }

            return list.OrderByDescending(p => p.Created).ToList();
        }

        public static async Task<ModpackInfo> CreateModpackAsync(
            string minecraftPath,
            string name,
            string gameVersion,
            string loader,
            string loaderVersion = "",
            MinecraftLauncher? launcher = null)
        {
            string id = SanitizeFolderName(name);
            string modpackDir = Path.Combine(GetModpacksFolder(minecraftPath), id);
            Directory.CreateDirectory(modpackDir);
            Directory.CreateDirectory(Path.Combine(modpackDir, "mods"));
            Directory.CreateDirectory(Path.Combine(modpackDir, "resourcepacks"));
            Directory.CreateDirectory(Path.Combine(modpackDir, "shaderpacks"));
            Directory.CreateDirectory(Path.Combine(modpackDir, "config"));

            await CreateVersionJsonAsync(minecraftPath, id, gameVersion, loader, loaderVersion, launcher);

            var info = new ModpackInfo
            {
                Id = id,
                Name = name,
                GameVersion = gameVersion,
                Loader = loader,
                LoaderVersion = loaderVersion,
                Created = DateTime.UtcNow,
                RootPath = modpackDir,
                VersionPath = Path.Combine(minecraftPath, "versions", id)
            };

            string metaJson = JsonSerializer.Serialize(info, jsonOptions);
            await File.WriteAllTextAsync(Path.Combine(modpackDir, "modpack.json"), metaJson);

            return info;
        }

        private static string ReadMainClassFromVersionJson(string minecraftPath, string versionId, string fallback)
        {
            try
            {
                string jsonPath = Path.Combine(minecraftPath, "versions", versionId, $"{versionId}.json");
                if (File.Exists(jsonPath))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath));
                    if (doc.RootElement.TryGetProperty("mainClass", out var mcProp))
                    {
                        string? mc = mcProp.GetString();
                        if (!string.IsNullOrWhiteSpace(mc))
                            return mc;
                    }
                }
            }
            catch { }
            return fallback;
        }

        private static async Task<string> InstallQuiltVersionAsync(string minecraftPath, string gameVersion, string loaderVersion)
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.Add("User-Agent", "RaytolfasLauncher/1.3");

            string chosenLoader = loaderVersion;
            if (string.IsNullOrWhiteSpace(chosenLoader))
            {
                string listJson = await client.GetStringAsync($"https://meta.quiltmc.org/v3/versions/loader/{gameVersion}");
                using var listDoc = JsonDocument.Parse(listJson);
                if (listDoc.RootElement.ValueKind == JsonValueKind.Array && listDoc.RootElement.GetArrayLength() > 0)
                {
                    var first = listDoc.RootElement[0];
                    if (first.TryGetProperty("loader", out var lObj) && lObj.TryGetProperty("version", out var vProp))
                        chosenLoader = vProp.GetString() ?? "";
                }
            }

            if (string.IsNullOrWhiteSpace(chosenLoader))
                throw new InvalidOperationException($"Quilt loader for Minecraft {gameVersion} was not found.");

            string profileJson = await client.GetStringAsync($"https://meta.quiltmc.org/v3/versions/loader/{gameVersion}/{chosenLoader}/profile/json");
            using var profDoc = JsonDocument.Parse(profileJson);
            string quiltId = profDoc.RootElement.TryGetProperty("id", out var idProp)
                ? (idProp.GetString() ?? $"quilt-loader-{chosenLoader}-{gameVersion}")
                : $"quilt-loader-{chosenLoader}-{gameVersion}";

            string dir = Path.Combine(minecraftPath, "versions", quiltId);
            Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(Path.Combine(dir, $"{quiltId}.json"), profileJson);
            return quiltId;
        }

        private static async Task CreateVersionJsonAsync(
            string minecraftPath,
            string id,
            string gameVersion,
            string loader,
            string loaderVersion,
            MinecraftLauncher? launcher = null)
        {
            string versionDir = Path.Combine(minecraftPath, "versions", id);
            Directory.CreateDirectory(versionDir);
            string versionJsonPath = Path.Combine(versionDir, $"{id}.json");

            string inheritsFrom = gameVersion;
            string mainClass = "net.minecraft.client.main.Main";
            string versionsRoot = Path.Combine(minecraftPath, "versions");

            if (loader.Equals("Fabric", StringComparison.OrdinalIgnoreCase))
            {
                string prefix = "fabric-loader-";
                string suffix = $"-{gameVersion}";

                string? existingFabric = Directory.Exists(versionsRoot)
                    ? Directory.GetDirectories(versionsRoot)
                        .Select(Path.GetFileName)
                        .FirstOrDefault(d => d != null && d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && d.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (!string.IsNullOrEmpty(existingFabric))
                {
                    inheritsFrom = existingFabric;
                    mainClass = ReadMainClassFromVersionJson(minecraftPath, existingFabric, "net.fabricmc.loader.impl.launch.knot.KnotClient");
                }
                else
                {
                    using var client = new HttpClient();
                    var fabric = new FabricInstaller(client);
                    string targetLoader = loaderVersion;
                    if (string.IsNullOrWhiteSpace(targetLoader))
                    {
                        var loaders = await fabric.GetLoaders(gameVersion);
                        var stable = loaders.FirstOrDefault(l => l.Stable) ?? loaders.FirstOrDefault();
                        targetLoader = stable?.Version ?? "";
                    }

                    if (string.IsNullOrWhiteSpace(targetLoader))
                        throw new InvalidOperationException($"Fabric loader for Minecraft {gameVersion} was not found.");

                    inheritsFrom = await fabric.Install(gameVersion, targetLoader, new MinecraftPath(minecraftPath));
                    mainClass = ReadMainClassFromVersionJson(minecraftPath, inheritsFrom, "net.fabricmc.loader.impl.launch.knot.KnotClient");
                }
            }
            else if (loader.Equals("Forge", StringComparison.OrdinalIgnoreCase))
            {
                string? existingForge = Directory.Exists(versionsRoot)
                    ? Directory.GetDirectories(versionsRoot)
                        .Select(Path.GetFileName)
                        .FirstOrDefault(d => d != null && d.Contains("forge", StringComparison.OrdinalIgnoreCase) && !d.Contains("neoforge", StringComparison.OrdinalIgnoreCase) && d.Contains(gameVersion, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (!string.IsNullOrEmpty(existingForge))
                {
                    inheritsFrom = existingForge;
                }
                else
                {
                    var mcLauncher = launcher ?? new MinecraftLauncher(new MinecraftPath(minecraftPath));
                    var forgeInstaller = new ForgeInstaller(mcLauncher);
                    if (!string.IsNullOrWhiteSpace(loaderVersion))
                    {
                        inheritsFrom = await forgeInstaller.Install(gameVersion, loaderVersion, new ForgeInstallOptions());
                    }
                    else
                    {
                        inheritsFrom = await forgeInstaller.Install(gameVersion, new ForgeInstallOptions());
                    }
                }

                mainClass = ReadMainClassFromVersionJson(minecraftPath, inheritsFrom, mainClass);
            }
            else if (loader.Equals("NeoForge", StringComparison.OrdinalIgnoreCase))
            {
                string? existingNeo = Directory.Exists(versionsRoot)
                    ? Directory.GetDirectories(versionsRoot)
                        .Select(Path.GetFileName)
                        .FirstOrDefault(d => d != null && d.Contains("neoforge", StringComparison.OrdinalIgnoreCase) && d.Contains(gameVersion, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (string.IsNullOrEmpty(existingNeo))
                    throw new InvalidOperationException($"NeoForge for Minecraft {gameVersion} is not installed.");

                inheritsFrom = existingNeo;
                mainClass = ReadMainClassFromVersionJson(minecraftPath, inheritsFrom, mainClass);
            }
            else if (loader.Equals("Quilt", StringComparison.OrdinalIgnoreCase))
            {
                string? existingQuilt = Directory.Exists(versionsRoot)
                    ? Directory.GetDirectories(versionsRoot)
                        .Select(Path.GetFileName)
                        .FirstOrDefault(d => d != null && d.Contains("quilt", StringComparison.OrdinalIgnoreCase) && d.Contains(gameVersion, StringComparison.OrdinalIgnoreCase))
                    : null;

                if (!string.IsNullOrEmpty(existingQuilt))
                {
                    inheritsFrom = existingQuilt;
                }
                else
                {
                    inheritsFrom = await InstallQuiltVersionAsync(minecraftPath, gameVersion, loaderVersion);
                }

                mainClass = ReadMainClassFromVersionJson(minecraftPath, inheritsFrom, "org.quiltmc.loader.impl.launch.knot.KnotClient");
            }
            else
            {
                inheritsFrom = gameVersion;
                mainClass = "net.minecraft.client.main.Main";
            }

            var rootObj = new Dictionary<string, object?>
            {
                ["id"] = id,
                ["inheritsFrom"] = inheritsFrom,
                ["time"] = DateTime.UtcNow.ToString("s") + "Z",
                ["releaseTime"] = DateTime.UtcNow.ToString("s") + "Z",
                ["type"] = "custom",
                ["mainClass"] = mainClass,
                ["libraries"] = new object[] { }
            };

            string jsonContent = JsonSerializer.Serialize(rootObj, jsonOptions);
            await File.WriteAllTextAsync(versionJsonPath, jsonContent);
        }

        public static void DeleteModpack(string minecraftPath, ModpackInfo pack)
        {
            try
            {
                if (Directory.Exists(pack.RootPath))
                    Directory.Delete(pack.RootPath, true);
            }
            catch { }

            try
            {
                string vPath = Path.Combine(minecraftPath, "versions", pack.Id);
                if (Directory.Exists(vPath))
                    Directory.Delete(vPath, true);
            }
            catch { }
        }

        public static void RenameModpack(ModpackInfo pack, string newName)
        {
            string trimmed = (newName ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                return;

            pack.Name = trimmed;

            if (!string.IsNullOrWhiteSpace(pack.RootPath) && Directory.Exists(pack.RootPath))
            {
                string metaPath = Path.Combine(pack.RootPath, "modpack.json");
                string metaJson = JsonSerializer.Serialize(pack, jsonOptions);
                File.WriteAllText(metaPath, metaJson);
            }
        }

        public static void SetModpackIcon(ModpackInfo pack, string sourceImagePath)
        {
            if (string.IsNullOrWhiteSpace(pack.RootPath) || !Directory.Exists(pack.RootPath))
                return;
            if (string.IsNullOrWhiteSpace(sourceImagePath) || !File.Exists(sourceImagePath))
                return;

            string ext = Path.GetExtension(sourceImagePath).ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(ext))
                ext = ".png";
            string destPath = Path.Combine(pack.RootPath, $"icon{ext}");
            File.Copy(sourceImagePath, destPath, true);
            pack.IconPath = destPath;

            string metaPath = Path.Combine(pack.RootPath, "modpack.json");
            File.WriteAllText(metaPath, JsonSerializer.Serialize(pack, jsonOptions));
        }

        public static async Task<ModpackInfo> CloneModpackAsync(
            string minecraftPath,
            ModpackInfo source,
            string newName,
            MinecraftLauncher? launcher = null)
        {
            var cloned = await CreateModpackAsync(minecraftPath, newName, source.GameVersion, source.Loader, source.LoaderVersion, launcher);

            void CopyDir(string fromDir, string toDir)
            {
                if (!Directory.Exists(fromDir))
                    return;
                Directory.CreateDirectory(toDir);
                foreach (string file in Directory.GetFiles(fromDir))
                {
                    string destFile = Path.Combine(toDir, Path.GetFileName(file));
                    File.Copy(file, destFile, true);
                }
                foreach (string subDir in Directory.GetDirectories(fromDir))
                {
                    CopyDir(subDir, Path.Combine(toDir, Path.GetFileName(subDir)));
                }
            }

            CopyDir(Path.Combine(source.RootPath, "mods"), Path.Combine(cloned.RootPath, "mods"));
            CopyDir(Path.Combine(source.RootPath, "resourcepacks"), Path.Combine(cloned.RootPath, "resourcepacks"));
            CopyDir(Path.Combine(source.RootPath, "shaderpacks"), Path.Combine(cloned.RootPath, "shaderpacks"));
            CopyDir(Path.Combine(source.RootPath, "config"), Path.Combine(cloned.RootPath, "config"));

            if (!string.IsNullOrWhiteSpace(source.IconPath) && File.Exists(source.IconPath))
            {
                SetModpackIcon(cloned, source.IconPath);
            }

            return cloned;
        }

        public static async Task ExportModpackToMrPackAsync(ModpackInfo pack, string outputPath)
        {
            if (File.Exists(outputPath))
                File.Delete(outputPath);

            using var archive = ZipFile.Open(outputPath, ZipArchiveMode.Create);

            var deps = new Dictionary<string, string>
            {
                ["minecraft"] = pack.GameVersion
            };

            if (!string.IsNullOrWhiteSpace(pack.LoaderVersion))
            {
                if (pack.Loader.Equals("Fabric", StringComparison.OrdinalIgnoreCase))
                    deps["fabric-loader"] = pack.LoaderVersion;
                else if (pack.Loader.Equals("Forge", StringComparison.OrdinalIgnoreCase))
                    deps["forge"] = pack.LoaderVersion;
                else if (pack.Loader.Equals("Quilt", StringComparison.OrdinalIgnoreCase))
                    deps["quilt-loader"] = pack.LoaderVersion;
                else if (pack.Loader.Equals("NeoForge", StringComparison.OrdinalIgnoreCase))
                    deps["neoforge"] = pack.LoaderVersion;
            }

            var indexObj = new Dictionary<string, object?>
            {
                ["formatVersion"] = 1,
                ["game"] = "minecraft",
                ["versionId"] = "1.0.0",
                ["name"] = pack.DisplayName,
                ["summary"] = $"Exported from Raytolfas Launcher ({pack.Loader} {pack.GameVersion})",
                ["files"] = new object[] { },
                ["dependencies"] = deps
            };

            var indexEntry = archive.CreateEntry("modrinth.index.json");
            using (var writer = new StreamWriter(indexEntry.Open()))
            {
                await writer.WriteAsync(JsonSerializer.Serialize(indexObj, jsonOptions));
            }

            void AddDirToArchive(string sourceDir, string entryPrefix)
            {
                if (!Directory.Exists(sourceDir))
                    return;

                foreach (string file in Directory.GetFiles(sourceDir, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(sourceDir, file).Replace('\\', '/');
                    archive.CreateEntryFromFile(file, $"overrides/{entryPrefix}/{rel}");
                }
            }

            AddDirToArchive(Path.Combine(pack.RootPath, "mods"), "mods");
            AddDirToArchive(Path.Combine(pack.RootPath, "resourcepacks"), "resourcepacks");
            AddDirToArchive(Path.Combine(pack.RootPath, "shaderpacks"), "shaderpacks");
            AddDirToArchive(Path.Combine(pack.RootPath, "config"), "config");
        }

        public static List<ModpackFileItem> GetInstalledFiles(ModpackInfo pack, string categoryFilter = "all")
        {
            var result = new List<ModpackFileItem>();

            void ScanDir(string dir, string cat)
            {
                if (!Directory.Exists(dir)) return;
                foreach (string file in Directory.GetFiles(dir))
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        bool isModDisabled = fi.Name.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase);
                        result.Add(new ModpackFileItem
                        {
                            FileName = fi.Name,
                            FullPath = fi.FullName,
                            Category = cat,
                            FileSizeFormatted = FormatFileSize(fi.Length),
                            IsEnabled = !isModDisabled
                        });
                    }
                    catch { }
                }
            }

            if (categoryFilter == "all" || categoryFilter == "mods")
                ScanDir(pack.ModsPath, "mods");
            if (categoryFilter == "all" || categoryFilter == "resourcepacks")
                ScanDir(pack.ResourcepacksPath, "resourcepacks");
            if (categoryFilter == "all" || categoryFilter == "shaderpacks")
                ScanDir(pack.ShaderpacksPath, "shaderpacks");

            return result.OrderBy(f => f.DisplayName).ToList();
        }

        public static string? ToggleFile(string fullPath)
        {
            try
            {
                if (!File.Exists(fullPath)) return null;

                string newPath;
                if (fullPath.EndsWith(".disabled", StringComparison.OrdinalIgnoreCase))
                {
                    newPath = fullPath.Substring(0, fullPath.Length - ".disabled".Length);
                }
                else
                {
                    newPath = fullPath + ".disabled";
                }

                if (File.Exists(newPath))
                    File.Delete(newPath);

                File.Move(fullPath, newPath);
                return newPath;
            }
            catch
            {
                return null;
            }
        }

        public static void DeleteFile(string fullPath)
        {
            try
            {
                if (File.Exists(fullPath))
                    File.Delete(fullPath);
            }
            catch { }
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes >= 1024 * 1024)
                return $"{bytes / (1024.0 * 1024.0):F1} MB";
            if (bytes >= 1024)
                return $"{bytes / 1024.0:F1} KB";
            return $"{bytes} B";
        }

        public static async Task<ModrinthSearchResponse> SearchModrinthAsync(
            string query,
            string projectType = "mod",
            string gameVersion = "",
            string loader = "",
            string index = "downloads",
            string category = "",
            int offset = 0,
            int limit = 20)
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("User-Agent", "RaytolfasLauncher/0.1.0");

            var facetsList = new List<string>();

            if (!string.IsNullOrWhiteSpace(projectType) && projectType != "all")
                facetsList.Add($"[\"project_type:{projectType}\"]");

            if (!string.IsNullOrWhiteSpace(gameVersion) && gameVersion != "Все" && gameVersion != "All")
                facetsList.Add($"[\"versions:{gameVersion}\"]");

            bool isMod = string.Equals(projectType, "mod", StringComparison.OrdinalIgnoreCase);
            if (isMod && !string.IsNullOrWhiteSpace(loader) && !loader.Equals("Vanilla", StringComparison.OrdinalIgnoreCase))
                facetsList.Add($"[\"categories:{loader.ToLowerInvariant()}\"]");

            if (!string.IsNullOrWhiteSpace(category) && category != "all")
                facetsList.Add($"[\"categories:{category.ToLowerInvariant()}\"]");

            string facetsParam = facetsList.Count > 0
                ? $"&facets=[{string.Join(",", facetsList)}]"
                : "";

            string indexParam = !string.IsNullOrWhiteSpace(index) ? $"&index={index}" : "&index=downloads";

            string url = $"https://api.modrinth.com/v2/search?query={Uri.EscapeDataString(query ?? "")}&offset={offset}&limit={limit}{indexParam}{facetsParam}";

            try
            {
                var response = await client.GetStringAsync(url);
                var searchResult = JsonSerializer.Deserialize<ModrinthSearchResponse>(response, jsonOptions);
                return searchResult ?? new ModrinthSearchResponse();
            }
            catch
            {
                return new ModrinthSearchResponse();
            }
        }

        public class ModrinthDownloadResult
        {
            public string Filename { get; set; } = "";
            public List<ModrinthDependency> Dependencies { get; set; } = new List<ModrinthDependency>();
        }

        public static async Task<string> DownloadModrinthProjectAsync(
            string projectId,
            string gameVersion,
            string loader,
            string destinationDirectory,
            IProgress<double>? progress = null,
            CancellationToken ct = default,
            string projectType = "mod")
        {
            var res = await DownloadModrinthProjectWithDepsAsync(projectId, gameVersion, loader, destinationDirectory, progress, ct, projectType);
            return res.Filename;
        }

        public static async Task<ModrinthDownloadResult> DownloadModrinthProjectWithDepsAsync(
            string projectId,
            string gameVersion,
            string loader,
            string destinationDirectory,
            IProgress<double>? progress = null,
            CancellationToken ct = default,
            string projectType = "mod")
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.Add("User-Agent", "RaytolfasLauncher/0.1.0");

            string versionsUrl = $"https://api.modrinth.com/v2/project/{projectId}/version";
            var queryParts = new List<string>();

            if (!string.IsNullOrWhiteSpace(gameVersion) && gameVersion != "Все")
                queryParts.Add($"game_versions=[\"{gameVersion}\"]");

            bool isMod = string.Equals(projectType, "mod", StringComparison.OrdinalIgnoreCase);
            if (isMod && !string.IsNullOrWhiteSpace(loader) && !loader.Equals("Vanilla", StringComparison.OrdinalIgnoreCase))
                queryParts.Add($"loaders=[\"{loader.ToLowerInvariant()}\"]");

            if (queryParts.Count > 0)
                versionsUrl += "?" + string.Join("&", queryParts);

            var json = await client.GetStringAsync(versionsUrl, ct);
            var versions = JsonSerializer.Deserialize<List<ModrinthProjectVersion>>(json, jsonOptions);

            if (versions == null || versions.Count == 0)
            {
                json = await client.GetStringAsync($"https://api.modrinth.com/v2/project/{projectId}/version", ct);
                versions = JsonSerializer.Deserialize<List<ModrinthProjectVersion>>(json, jsonOptions);
            }

            if (versions == null || versions.Count == 0)
                throw new InvalidOperationException("Не найдено совместимых файлов для загрузки на Modrinth.");

            var latestVer = versions[0];
            if (!string.IsNullOrWhiteSpace(gameVersion) && versions.Count > 1)
            {
                string majorPrefix = gameVersion;
                int dotCount = majorPrefix.Count(c => c == '.');
                if (dotCount >= 2)
                {
                    int lastDot = majorPrefix.LastIndexOf('.');
                    majorPrefix = majorPrefix.Substring(0, lastDot);
                }

                var compatibleVer = versions.FirstOrDefault(v => v.GameVersions != null && v.GameVersions.Any(gv => gv.StartsWith(majorPrefix)));
                if (compatibleVer != null)
                    latestVer = compatibleVer;
            }

            var primaryFile = latestVer.Files.FirstOrDefault(f => f.Primary) ?? latestVer.Files.FirstOrDefault();

            if (primaryFile == null || string.IsNullOrEmpty(primaryFile.Url))
                throw new InvalidOperationException("У данной версии отсутствуют доступные для загрузки файлы.");

            Directory.CreateDirectory(destinationDirectory);
            string destinationFile = Path.Combine(destinationDirectory, primaryFile.Filename);

            using var response = await client.GetAsync(primaryFile.Url, HttpCompletionOption.ResponseHeadersRead, ct);
            response.EnsureSuccessStatusCode();

            long totalBytes = response.Content.Headers.ContentLength ?? primaryFile.Size;

            using var sourceStream = await response.Content.ReadAsStreamAsync(ct);
            using var destStream = new FileStream(destinationFile, FileMode.Create, FileAccess.Write, FileShare.None);

            var buffer = new byte[81920];
            long bytesReadTotal = 0;
            int bytesRead;

            while ((bytesRead = await sourceStream.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
            {
                await destStream.WriteAsync(buffer, 0, bytesRead, ct);
                bytesReadTotal += bytesRead;

                if (totalBytes > 0 && progress != null)
                {
                    progress.Report((double)bytesReadTotal / totalBytes * 100.0);
                }
            }

            return new ModrinthDownloadResult
            {
                Filename = primaryFile.Filename,
                Dependencies = latestVer.Dependencies ?? new List<ModrinthDependency>()
            };
        }
    }
}
