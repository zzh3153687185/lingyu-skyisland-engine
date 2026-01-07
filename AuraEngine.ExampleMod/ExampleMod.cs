using AuraEngine.Framework;
using AuraEngine.Framework.Initialize;
using AuraEngine.Framework.Render;
using AuraEngine.Profile;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;

namespace AuraEngine.ExampleMod;

public class GammaShader(Effect eff) : MGShader(eff)
{
    public override void ApplyParameters()
    {
        this.InnerEffect.Parameters["iGamma"]?.SetValue(Gamma);
        base.ApplyParameters();
    }

    public float Gamma { get; set; }
}

public class ExampleMod
{
    public static ExampleMod Instance { get; private set; }

    [GameInitializer(100)]
    public static void InitializeMod()
    {
        Instance = new();
        Instance.OnModLoad();
    }

    private MyModSettings _settings = null!;
    private ContentManager _content = null!;
    private Effect _gammaEffect = null!;
    ShaderProduction<GammaShader>? _runningProd;
    private readonly string _modDirectoryName = "TestMod";

    public void OnModLoad()
    {
        this._settings = (MyModSettings)SettingsRegistry.RegisterModSettings(
                this._modDirectoryName,
                typeof(MyModSettings)
            ); 

        _gammaEffect = LoadingUtil.LoadEffect(Path.Combine(ModConfig.GetModsPath(), _modDirectoryName, "eff_gamma.fx"));
        GameStates.AfterSceneChanged += this.GameStates_AfterSceneChanged;
        GameStates.BeforeDraw += this.GameStates_BeforeDraw;
    }

    private void GameStates_BeforeDraw(GameTime obj)
    {
        if (_runningProd is null) return;
        _runningProd.Shader.Gamma = 1.0f - _settings.TestOption * 0.1f;
    }

    private void GameStates_AfterSceneChanged()
    {
        var scene = GameStates.CurrentScene;
        var data = scene.Data;
        var prod = data.SurfaceManager.Default.AppendProduction(
            new ShaderProduction<GammaShader>(new GammaShader(_gammaEffect))
        );
        _runningProd = prod;
    }

    public void OnModUnload()
    {
        SettingsRegistry.UnregisterModSettings(this._modDirectoryName);
    }

    public void SaveSettings()
    {
        SettingsRegistry.SaveModSettings(this._modDirectoryName);
    }

    public MyModSettings GetSettings()
    {
        return this._settings;
    }
}