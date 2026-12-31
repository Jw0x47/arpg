using System;
using System.IO;
using Ashenfall.Persistence;
using UnityEngine;

namespace Ashenfall.Game
{
    // Keep this type and its script GUID stable. Main.unity has a single entry point.
    public sealed class GameBootstrapper : MonoBehaviour
    {
        public AshenfallGameDirector Director { get; private set; }

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            int capture = Array.IndexOf(args, "-visual-showcase");
            bool smoke = Array.IndexOf(args, "-batch-smoke") >= 0;
            bool demo = capture >= 0 || smoke;
            try
            {
                var storage = demo
                    ? new SaveManager(Path.Combine(Path.GetTempPath(), "ashenfall-" + Guid.NewGuid().ToString("N")))
                    : new SaveManager();
                Director = gameObject.AddComponent<AshenfallGameDirector>();
                Director.Initialize(storage, demo);
                if (demo)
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
