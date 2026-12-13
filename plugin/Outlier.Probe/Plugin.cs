using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace Outlier.Probe;

// Phase 0 feasibility probe for the Outlier plugin.
// It changes nothing in FM: it reads data through FM's own binding system,
// writes what it finds to BepInEx\outlier-probe\, and draws a small test
// chart in the bottom-left corner to prove custom drawing works.
[BepInPlugin(Guid, "Outlier Probe", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "fm.outlier.probe";
    public const string Version = "0.1.0";

    internal static ManualLogSource L;

    public override void Load()
    {
        L = Log;
        L.LogInfo($"Outlier Probe {Version} loaded (Unity {Application.unityVersion}, FM {Application.version})");
        Out.Start();
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<Runner>();
            AddComponent<Runner>();
            L.LogInfo("probe: runner attached");
        }
        catch (Exception e)
        {
            L.LogError("probe: could not attach runner: " + e);
        }
    }
}

public class Runner : MonoBehaviour
{
    public Runner(IntPtr ptr) : base(ptr) { }

    private void Update()
    {
        try { Probe.Tick(); }
        catch (Exception e) { Out.Line("tick error: " + e.Message); }
    }
}
