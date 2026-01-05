using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;
using System.Threading.Tasks;

namespace AuraEngine.Scenes;

/// <summary>
/// A simple scene that shows a "Saving..." message while the world is being saved,
/// then transitions to the main menu (UIScene).
/// </summary>
internal sealed class SavingScene : Scene<ISavingSceneData>
{
    private class SavingSurfaces : SurfaceManager
    {
        public SavingSurfaces()
        {
            Default.Size = SurfaceSize.AspectRatio(800, 480);
            Default.Sampler = SamplerState.AnisotropicClamp;
        }
    }

    private class SavingSceneData : SceneData<SavingSurfaces, ComponentManager<SavingSceneData>>, ISavingSceneData
    {
        public World World { get; }
        public SavingOverlay Overlay { get; }

        public SavingSceneData(World world)
        {
            this.World = world;
            this.Overlay = new SavingOverlay { Surface = this.SurfaceManager.Default };
        }
    }

    private Task? _saveTask;
    private bool _saveCompleted = false;
    private float _minDisplayTime = 0f;
    private const float MIN_DISPLAY_FRAMES = 60f; // Show for at least 1 second

    public SavingScene(World world)
    {
        SavingSceneData data = new SavingSceneData(world);
        this.Data = data;

        // Add overlay after scene is initialized
        this.Initialize += () =>
        {
            data.ComponentManager.AddInstance(data.Overlay);
        };

        // Start saving in background
        this._saveTask = Task.Run(() =>
        {
            world.Dispose();
        });
    }

    public override void Update(GameTime args)
    {
        base.Update(args);

        this._minDisplayTime += 1f;

        // Check if save is complete and minimum display time has passed
        if (this._saveTask != null && this._saveTask.IsCompleted && !this._saveCompleted)
        {
            if (this._minDisplayTime >= MIN_DISPLAY_FRAMES)
            {
                this._saveCompleted = true;
                TransitionToMainMenu();
            }
        }

        // Handle exceptions from save task
        if (this._saveTask != null && this._saveTask.IsFaulted)
        {
            throw this._saveTask.Exception?.InnerException ?? new Exception("Save failed");
        }
    }

    private void TransitionToMainMenu()
    {
        // Create background music for UIScene
        string musicPath = Musics.MusicHeavenAwaits ?? Path.Combine("Content", "Musics", "heaven_awaits.ogg");
        DynamicSongFactory musicFactory = new(musicPath);
        DynamicSong music = musicFactory.CreateInstance();
        music.Play();

        // Navigate to UIScene
        GameStates.ChangeScene(new UIScene(new BackgroundMusicData(music)));
    }

    /// <summary>
    /// Simple implementation of IBackgroundMusicData for passing to UIScene.
    /// </summary>
    private class BackgroundMusicData : IBackgroundMusicData
    {
        public DynamicSong? BackgroundMusic { get; }

        public BackgroundMusicData(DynamicSong music)
        {
            this.BackgroundMusic = music;
        }
    }

    /// <summary>
    /// Overlay that displays a dark background with "Saving..." text.
    /// </summary>
    private class SavingOverlay : GameEntity<ISavingSceneData>
    {
        private float _dotTimer = 0f;
        private int _dotCount = 0;

        public override void Update(IFrameEventArgs args)
        {
            // Animate dots
            this._dotTimer += args.TimeElapsed;
            if (this._dotTimer >= 10f) // Change dots every ~10 frames
            {
                this._dotTimer = 0f;
                this._dotCount = (this._dotCount + 1) % 4;
            }
        }

        public override void Draw(IFrameEventArgs args)
        {
            AuraSpriteBatch spb = GameStates.Global.SpriteBatch;
            vec2 resolution = this.Surface.XY(1f, 1f);

            // Draw dark background
            spb.Draw(Textures.PixUnit, new rect(0, 0, resolution.X, resolution.Y), null,
                new col(0.05f, 0.05f, 0.08f, 1f), 0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.01f);

            // Draw "Saving" text with animated dots
            string dots = new string('.', this._dotCount);
            string text = "Saving" + dots;

            FontWrapper font = Fonts.Unifont;
            float scale = 1.5f;
            vec2 textSize = font.MeasureString(text) * scale;
            vec2 center = resolution / 2f;

            // Shadow
            spb.DrawString(font, text, center + new vec2(2f, 2f), new col(0f, 0f, 0f, 0.8f),
                0f, textSize / (2f * scale), scale, SpriteEffects.None, 0.1f, null);

            // Main text
            spb.DrawString(font, text, center, col.White,
                0f, textSize / (2f * scale), scale, SpriteEffects.None, 0.11f, null);
        }
    }
}

/// <summary>
/// Interface for SavingScene data.
/// </summary>
internal interface ISavingSceneData : ISceneData
{
    World World { get; }
}
