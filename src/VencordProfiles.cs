using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Nodes;

namespace control_center;

/// <summary>
/// Lightweight Vencord profile registry.
///
/// Profiles never move files around. The user's original Vencord stays in
/// %APPDATA%\Vencord, while the AI build lives in %APPDATA%\Vencord.profiles\ai.
/// The tiny loader written into Discord's app.asar decides which dist and data
/// directory to load, so switching is just an atomic write of active.json.
/// </summary>
public sealed class VencordProfileInfo
{
    public string Id { get; init; } = "";
    public string Directory { get; init; } = "";
    public bool IsUser { get; init; }
    public DateTime CreatedAt { get; set; }

    public bool Exists => System.IO.Directory.Exists(Directory);

    public bool Usable =>
        System.IO.File.Exists(System.IO.Path.Combine(Directory, "dist", "patcher.js"));
}

public static class VencordProfiles
{
    public const string UserId = "user";
    public const string AiId = "ai";
    public const string NoneId = "none";

    // Prefer the APPDATA environment variable because the Discord loader reads
    // process.env.APPDATA. This keeps the control center and the loader looking
    // at exactly the same folder even on systems with redirected profiles.
    public static string AppData =>
        Environment.GetEnvironmentVariable("APPDATA") is { Length: > 0 } env
            ? env
            : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

    public static string Root => Path.Combine(AppData, "Vencord.profiles");
    public static string UserDir => Path.Combine(AppData, "Vencord");
    public static string AiDir => Path.Combine(Root, "ai");
    public static string ActiveFile => Path.Combine(Root, "active.json");
    public static string MetaFile => Path.Combine(Root, "profiles.json");

    public static bool UserExists => Directory.Exists(UserDir);
    public static bool UserUsable => File.Exists(Path.Combine(UserDir, "dist", "patcher.js"));
    public static bool AiExists => Directory.Exists(AiDir);
    public static bool AiUsable => File.Exists(Path.Combine(AiDir, "dist", "patcher.js"));

    public static void EnsureRoot()
    {
        Directory.CreateDirectory(Root);
    }

    public static List<VencordProfileInfo> Scan()
    {
        var result = new List<VencordProfileInfo>();
        try
        {
            EnsureRoot();
            JsonObject meta = LoadMeta();

            if (UserExists)
            {
                result.Add(new VencordProfileInfo
                {
                    Id = UserId,
                    Directory = UserDir,
                    IsUser = true,
                    CreatedAt = GetCreatedAt(meta, UserId, UserDir)
                });
            }

            if (AiExists)
            {
                result.Add(new VencordProfileInfo
                {
                    Id = AiId,
                    Directory = AiDir,
                    IsUser = false,
                    CreatedAt = GetCreatedAt(meta, AiId, AiDir)
                });
            }
        }
        catch
        {
            // Never let profile discovery break the launcher.
        }

        return result;
    }

    public static string GetActive()
    {
        try
        {
            EnsureRoot();
            if (!File.Exists(ActiveFile))
                return "";

            JsonNode? node = JsonNode.Parse(File.ReadAllText(ActiveFile));
            return node?["profile"]?.GetValue<string>() ?? "";
        }
        catch
        {
            return "";
        }
    }

    public static void SetActive(string id)
    {
        EnsureRoot();
        string tmp = ActiveFile + ".tmp";
        File.WriteAllText(tmp, new JsonObject { ["profile"] = id }.ToJsonString());
        File.Move(tmp, ActiveFile, true);
    }

    /// <summary>
    /// Keeps active.json pointing at an existing profile. Falls back to the
    /// user's Vencord first, then to the AI profile, then to "none".
    /// </summary>
    public static void NormalizeActive()
    {
        try
        {
            string active = GetActive();
            if (active == AiId && AiUsable) return;
            if (active == UserId && UserUsable) return;
            if (active == NoneId) return;

            if (UserUsable) { SetActive(UserId); return; }
            if (AiUsable) { SetActive(AiId); return; }
            SetActive(NoneId);
        }
        catch
        {
            // Status display must never fail because AppData is read-only.
        }
    }

    public static void Touch(string id, bool updated = false, string? appVersion = null, DateTime? createdAt = null)
    {
        try
        {
            EnsureRoot();
            JsonObject meta = LoadMeta();
            if (meta["profiles"] is not JsonObject profiles)
            {
                profiles = new JsonObject();
                meta["profiles"] = profiles;
            }

            if (profiles[id] is not JsonObject profile)
            {
                profile = new JsonObject();
                profiles[id] = profile;
            }

            if (profile["createdAt"] == null)
                profile["createdAt"] = (createdAt ?? DateTime.Now).ToString("O");

            if (updated || profile["updatedAt"] == null)
                profile["updatedAt"] = DateTime.Now.ToString("O");

            if (!string.IsNullOrEmpty(appVersion))
                profile["appVersion"] = appVersion;

            SaveMeta(meta);
        }
        catch
        {
            // Metadata is cosmetic; never break the install because of it.
        }
    }

    public static string GetAppVersion(string id)
    {
        try
        {
            JsonObject meta = LoadMeta();
            if (meta["profiles"] is JsonObject profiles &&
                profiles[id] is JsonObject profile)
            {
                return profile["appVersion"]?.GetValue<string>() ?? "";
            }
        }
        catch { }

        return "";
    }

    /// <summary>
    /// Drops metadata for a profile that no longer exists, so a later reinstall
    /// starts with a fresh creation date instead of inheriting an old one.
    /// </summary>
    public static void Forget(string id)
    {
        try
        {
            EnsureRoot();
            JsonObject meta = LoadMeta();
            if (meta["profiles"] is JsonObject profiles && profiles.Remove(id))
                SaveMeta(meta);
        }
        catch { }
    }

    private static DateTime GetCreatedAt(JsonObject meta, string id, string dir)
    {
        try
        {
            if (meta["profiles"] is JsonObject profiles &&
                profiles[id] is JsonObject profile &&
                profile["createdAt"] is JsonNode node)
            {
                string text = node.GetValue<string>();
                if (DateTime.TryParse(text, out DateTime parsed))
                    return parsed;
            }
        }
        catch { }

        try
        {
            DateTime created = Directory.GetCreationTime(dir);
            if (created.Year >= 2000)
            {
                Touch(id, createdAt: created);
                return created;
            }
        }
        catch { }

        Touch(id);
        return DateTime.Now;
    }

    private static JsonObject LoadMeta()
    {
        try
        {
            EnsureRoot();
            if (File.Exists(MetaFile))
            {
                JsonNode? node = JsonNode.Parse(File.ReadAllText(MetaFile));
                if (node is JsonObject obj)
                    return obj;
            }
        }
        catch { }

        return new JsonObject();
    }

    private static void SaveMeta(JsonObject meta)
    {
        EnsureRoot();
        string tmp = MetaFile + ".tmp";
        File.WriteAllText(tmp, meta.ToJsonString());
        File.Move(tmp, MetaFile, true);
    }
}
