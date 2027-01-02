using System;
using System.IO;
using UnityEngine;

namespace Ashenfall.Core
{
    public static class BuildStamp
    {
        public const string Version = "v0.2.0";

        [Serializable]
        sealed class StampDto
        {
            public string version;
            public string commit;
            public string serial;
            public string builtAtUtc;
        }

        static bool resolved;
        static string version = Version;
        static string commit = "devbuild";
        static string serial = "AF-DEVBUILD";

        public static string Commit { get { Ensure(); return commit; } }
        public static string Serial { get { Ensure(); return serial; } }
        public static string DisplayId { get { Ensure(); return $"{version}   /   {serial}"; } }

        static void Ensure()
        {
            if (resolved) return;
            resolved = true;
            try
            {
                string stampPath = Path.Combine(Application.dataPath, "build-stamp.json");
                if (File.Exists(stampPath))
                {
                    var dto = JsonUtility.FromJson<StampDto>(File.ReadAllText(stampPath));
                    if (dto != null)
                    {
                        if (!string.IsNullOrWhiteSpace(dto.version)) version = dto.version.Trim();
                        if (!string.IsNullOrWhiteSpace(dto.commit)) commit = dto.commit.Trim();
                        serial = !string.IsNullOrWhiteSpace(dto.serial)
                            ? dto.serial.Trim()
                            : "AF-" + commit.ToUpperInvariant();
                        return;
                    }
                }
            }
            catch
            {
                // Fall back to live .git/HEAD resolution below.
            }

            string dir = Application.dataPath;
            for (int depth = 0; depth < 4 && !string.IsNullOrEmpty(dir); depth++)
            {
                string gitSha = ResolveGitShortSha(dir);
                if (gitSha != null)
                {
                    commit = gitSha;
                    serial = "AF-" + gitSha.ToUpperInvariant();
                    return;
                }
                dir = Path.GetDirectoryName(dir);
            }
        }

        public static string ResolveGitShortSha(string repoRoot)
        {
            if (string.IsNullOrEmpty(repoRoot)) return null;
            string dotGit = Path.Combine(repoRoot, ".git");
            string gitDir = dotGit;
            if (File.Exists(dotGit))
            {
                string line = File.ReadAllText(dotGit).Trim();
                if (!line.StartsWith("gitdir:", StringComparison.OrdinalIgnoreCase)) return null;
                string rel = line.Substring(7).Trim();
                gitDir = Path.IsPathRooted(rel) ? rel : Path.GetFullPath(Path.Combine(repoRoot, rel));
            }
            if (!Directory.Exists(gitDir)) return null;

            string headPath = Path.Combine(gitDir, "HEAD");
            if (!File.Exists(headPath)) return null;
            string head = File.ReadAllText(headPath).Trim();
            string sha = null;
            if (head.StartsWith("ref:", StringComparison.OrdinalIgnoreCase))
            {
                string refName = head.Substring(4).Trim();
                string refPath = Path.Combine(gitDir, refName.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(refPath))
                    sha = File.ReadAllText(refPath).Trim();
                else
                {
                    string packedPath = Path.Combine(gitDir, "packed-refs");
                    if (File.Exists(packedPath))
                    {
                        foreach (string entry in File.ReadAllLines(packedPath))
                        {
                            if (string.IsNullOrWhiteSpace(entry) || entry.StartsWith("#") || entry.StartsWith("^"))
                                continue;
                            int sp = entry.IndexOf(' ');
                            if (sp > 0 && entry.Substring(sp + 1).Trim() == refName)
                            {
                                sha = entry.Substring(0, sp).Trim();
                                break;
                            }
                        }
                    }
                }
            }
            else
            {
                sha = head;
            }
            if (string.IsNullOrEmpty(sha) || sha.Length < 8) return null;
            for (int i = 0; i < 8; i++)
            {
                char c = sha[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return null;
            }
            return sha.Substring(0, 8).ToLowerInvariant();
        }

        public static string FormatTelemetry(RuntimePlatform platform, int seed, string district,
            float y, string contract, string timerText, int finds, int kills) =>
            $"Ashenfall {DisplayId} • {platform} • Seed {seed} • {district} • Y {y:+0.0;-0.0;0.0}m • {contract ?? "Free roam"} • {timerText} • {finds} finds / {kills} kills";

        public static string FormatHudOverlay(int seed, string district, float y,
            string contract, string timerText, int finds, int kills) =>
            $"{version} / {Serial}  •  Seed {seed}  •  {district} (Y {y:+0.0;-0.0;0.0}m)  •  {contract ?? "Explore"}  •  {timerText}  •  {finds} finds / {kills} kills";
    }
}
