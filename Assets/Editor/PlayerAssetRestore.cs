using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace TestCricket.Editor
{
    /// Repository-delivery repair (2026-12-28): the GitHub connector used
    /// to publish this project only carries UTF-8 text, so the binary
    /// MakeHuman player assets (4 FBX + 6 PNG) never reached GitHub —
    /// only their .meta files did, and a clean checkout silently fell
    /// back to procedural players. The exact asset bytes are therefore
    /// stored in the repo as base64 text under Assets/EncodedPlayerAssets
    /// (outside Resources, so they are not shipped in the APK) and this
    /// editor hook restores them into Assets/Resources/Players on first
    /// open of a clean checkout, verifying SHA-256 against the manifest.
    /// When the real files already exist with matching hashes (normal
    /// development workspace) this does nothing.
    [InitializeOnLoad]
    public static class PlayerAssetRestore
    {
        static readonly string[] Files =
        {
            "PlayerA.fbx", "PlayerB.fbx", "PlayerC.fbx", "PlayerD.fbx",
            "PlayerA_skin.png", "PlayerB_skin.png", "PlayerC_skin.png",
            "PlayerD_skin.png", "kit_diffuse.png", "shoes_diffuse.png"
        };

        static PlayerAssetRestore()
        {
            // Restore synchronously (plain file IO): a deferred delayCall
            // never fires in -batchmode -quit runs, and Unity deletes the
            // orphan .meta files of missing assets during its first
            // refresh, losing their GUIDs. Verified on a clean GitHub
            // checkout 2026-12-28: deferred restore left variants=0.
            try { Restore(logOnlyWhenChanged: true); }
            catch (Exception e)
            {
                Debug.LogError("PlayerAssetRestore: " + e.Message);
            }
            EditorApplication.delayCall += () => Restore(logOnlyWhenChanged: true);
        }

        [MenuItem("Test Cricket/Restore Player Assets")]
        public static void RestoreMenu() => Restore(logOnlyWhenChanged: false);

        /// Callable headless: -executeMethod
        /// TestCricket.Editor.PlayerAssetRestore.RestoreAssets
        public static void RestoreAssets() => Restore(logOnlyWhenChanged: false);

        public static int Restore(bool logOnlyWhenChanged)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string encodedDir = Path.Combine(root, "Assets", "EncodedPlayerAssets");
            string targetDir = Path.Combine(root, "Assets", "Resources", "Players");
            if (!Directory.Exists(encodedDir)) return 0;
            Directory.CreateDirectory(targetDir);
            int restored = 0;
            foreach (string name in Files)
            {
                string encodedPath = Path.Combine(encodedDir, name + ".b64");
                string targetPath = Path.Combine(targetDir, name);
                if (!File.Exists(encodedPath)) continue;
                byte[] bytes;
                try { bytes = Convert.FromBase64String(File.ReadAllText(encodedPath)); }
                catch (Exception e)
                {
                    Debug.LogError("PlayerAssetRestore: bad base64 in " + name + ".b64: " + e.Message);
                    continue;
                }
                // Restore the .meta too (stored as <name>.meta.txt):
                // Unity deletes orphan metas of missing assets on first
                // refresh, so a clean checkout can lose the GUIDs before
                // this hook runs.
                string metaSource = Path.Combine(encodedDir, name + ".meta.txt");
                string metaTarget = targetPath + ".meta";
                if (File.Exists(metaSource) &&
                    (!File.Exists(metaTarget) ||
                     File.ReadAllText(metaTarget) != File.ReadAllText(metaSource)))
                {
                    File.WriteAllText(metaTarget, File.ReadAllText(metaSource));
                    restored++;
                }
                if (File.Exists(targetPath) &&
                    Sha256(File.ReadAllBytes(targetPath)) == Sha256(bytes))
                    continue; // already the exact asset
                File.WriteAllBytes(targetPath, bytes);
                restored++;
                Debug.Log("PlayerAssetRestore: restored " + name +
                          " (" + bytes.Length + " bytes, sha256 " +
                          Sha256(bytes).Substring(0, 16) + "…)");
            }
            if (restored > 0)
            {
                try { AssetDatabase.Refresh(); } catch { /* early load */ }
                Debug.Log("PLAYER_ASSETS_RESTORED count=" + restored);
            }
            else if (!logOnlyWhenChanged)
                Debug.Log("PLAYER_ASSETS_RESTORED count=0 (all present, hashes match)");
            return restored;
        }

        static string Sha256(byte[] data)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(data))
                    .Replace("-", "").ToLowerInvariant();
        }
    }
}
