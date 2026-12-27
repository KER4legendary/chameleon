using System;
using Chameleon.UI;
using UnityEditor;
using UnityEngine;

namespace Chameleon.EditorTools
{
    internal static class MenuChecks
    {
        [MenuItem("Chameleon/Camp/Check menu")]
        private static void CheckAsset() =>
            Validate(AssetDatabase.LoadAssetAtPath<MenuArt>("Assets/_Project/Configs/MenuArt.asset"));

        internal static void Validate(MenuArt art)
        {
            if (!art || !art.Complete || art.IntroSeconds < art.FadeIn || art.FadeIn <= 0 ||
                art.FadeOut <= 0 || art.FlightSeconds <= 0)
                throw new InvalidOperationException("Check menu artwork and timings.");

            foreach (var (w,h) in new[] { (1280,720), (1280,960), (1440,900), (1920,1080), (3440,1440), (3840,2160) })
            foreach (float preference in new[] { .8f, 1f, 1.1f })
            {
                float scale = BreathStyle.HudScale(w, h, preference);
                if (!(scale > 0) || w / scale < 1039 || h / scale < 623)
                    throw new InvalidOperationException($"HUD clipped at {w}×{h}, scale {preference}.");
            }

            int frames = 0;
            foreach (float aspect in new[] { 4f/3, 16f/10, 16f/9, 21f/9, 32f/9 })
            {
                for (int step = 0; step <= 120; step++)
                {
                    var pose = art.Overview(art.FlightSeconds * step / 120f, aspect, out float size);
                    var ray = pose.rotation * Vector3.forward;
                    if (!(size > 0) || !(ray.y < 0))
                        throw new InvalidOperationException("Invalid menu camera.");
                    for (int i = 0; i < 4; i++)
                    {
                        var local = new Vector3((i % 2 == 0 ? -1 : 1) * size * aspect, (i < 2 ? -1 : 1) * size, 0);
                        var origin = pose.position + pose.rotation * local;
                        var ground = origin - ray * (origin.y / ray.y);
                        if (!(Mathf.Abs(ground.x) < 72 && Mathf.Abs(ground.z) < 72))
                            throw new InvalidOperationException($"Terrain ends inside the menu at {aspect}, step {step}.");
                    }
                    ++frames;
                }
            }
            Debug.Log($"[Camp] Menu textures and timings OK. {frames} camera views fit the terrain.");
        }
    }
}
