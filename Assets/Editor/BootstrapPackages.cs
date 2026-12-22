#if UNITY_EDITOR
using System.Threading;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEngine;

namespace Chameleon.EditorTools
{
    /// One-shot bootstrap: добавляет пакеты недели 0.
    /// Запуск: Unity -batchmode -projectPath . -executeMethod Chameleon.EditorTools.BootstrapPackages.AddAll -quit
    public static class BootstrapPackages
    {
        private static readonly string[] Packages =
        {
            "com.unity.render-pipelines.universal", // URP — мультяшный рендер
            "com.unity.netcode.gameobjects",        // NGO — неткод 5+1
            "com.unity.transport",                  // Unity Transport — прямое подключение по IP
            "com.unity.inputsystem"                 // новый Input System
        };

        public static void AddAll()
        {
            foreach (var pkg in Packages)
            {
                if (!Add(pkg)) EditorApplication.Exit(1);
            }
            Debug.Log("[BootstrapPackages] Все пакеты установлены, проект готов.");
            EditorApplication.Exit(0);
        }

        private static bool Add(string package)
        {
            Debug.Log($"[BootstrapPackages] Добавляю {package} ...");
            var request = Client.Add(package);
            while (!request.IsCompleted)
            {
                Thread.Sleep(200);
            }
            if (request.Status == StatusCode.Success)
            {
                Debug.Log($"[BootstrapPackages] OK {package} -> {request.Result.version}");
                return true;
            }
            Debug.LogError($"[BootstrapPackages] FAILED {package}: {request.Error.message}");
            return false;
        }
    }
}
#endif
