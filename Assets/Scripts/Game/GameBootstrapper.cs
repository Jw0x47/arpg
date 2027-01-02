using System;
using System.IO;
using Ashenfall.Persistence;
using UnityEngine;
using Ashenfall.World;

namespace Ashenfall.Game
{
    // Keep this type and its script GUID stable. Main.unity has a single entry point.
    public sealed class GameBootstrapper : MonoBehaviour
    {
        public AshenfallGameDirector Director { get; private set; }

        string loadError;

        void OnGUI()
        {
            if (loadError != null) GUI.Box(new Rect(20, 20, Screen.width - 40, 90), loadError);
        }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            int capture = Array.IndexOf(args, "-visual-showcase");
            int harvestPlay = Array.IndexOf(args, "-harvest-playtest");
            bool smoke = Array.IndexOf(args, "-batch-smoke") >= 0;
            bool demo = capture >= 0 || smoke || harvestPlay >= 0;
            try
            {
                var storage = demo
                    ? new SaveManager(Path.Combine(Path.GetTempPath(), "ashenfall-" + Guid.NewGuid().ToString("N")))
                    : new SaveManager();
                HarvestDesign harvest = null;
                bool verification = capture >= 0 || smoke;
#if UNITY_EDITOR
                verification |= Environment.GetEnvironmentVariable("ASHENFALL_TEST_VAULTS") == "1";
#endif
                if (!verification)
                {
                    var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
                    if (!asset) loadError = "World data is missing.";
                    else if (!HarvestDesign.TryParse(asset.text, out harvest, out var error))
                        loadError = "World load failed. " + error;
                    if (loadError != null)
                    {
                        Debug.LogError(loadError);
                        return;
                    }
                    storage = new SaveManager(Path.Combine(storage.DirectoryPath, "Harvest"));
                }
                Director = gameObject.AddComponent<AshenfallGameDirector>();
                Director.Initialize(storage, demo, harvest);
                if (harvestPlay >= 0)
                    Director.RunHarvestPlaytest(Path.GetFullPath(args[harvestPlay + 1]));
                else if (demo)
                    Director.RunVerification(smoke ? null : Path.GetFullPath(args[capture + 1]));
            }
            catch (Exception e)
            {
                if (!demo) throw;
                Debug.LogException(e);
                Application.Quit(1);
            }
        }
    }
}
