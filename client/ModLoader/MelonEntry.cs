#if !BEPINEX
using APNestClient.ModLoader;
using MelonLoader;

[assembly:MelonInfo(typeof(APNestClient.MelonEntry), "APNest-Client", "1.0.0-pre-1", "vergeslich03")]

namespace APNestClient;

public class MelonEntry : MelonMod
{
    private ModCore _core;

    public override void OnInitializeMelon()
    {
        Logger.Init(LoggerInstance);
        _core = new ModCore();
        _core.Initialize(new ModConfig());
    }

    public override void OnUpdate() => _core.Update();
}
#endif