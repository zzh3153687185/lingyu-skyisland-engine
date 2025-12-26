using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace AuraEngine.Scenes;

public sealed class WorldSelectScene : Scene<WorldSelectScene.WorldSelectSceneData>
{
    public sealed class WorldSelectSurfaceManager : SurfaceManager
    {
        public WorldSelectSurfaceManager()
        {
            this.Default.Size = SurfaceSize.AspectRatio(800, 480);
            this.Default.Blend = BlendState.AlphaBlend;
            this.Default.Sampler = SamplerState.AnisotropicClamp;
        }
    }

    public sealed class WorldSelectSceneData : SceneData<WorldSelectSurfaceManager, ComponentManager<WorldSelectSceneData>>
    {
        public Controls Controls { get; } = new();
    }

    public sealed class Controls : GameObject<WorldSelectSceneData>
    {
        private const int PageCount = 12;
        private const int ItemsPerPage = 6;
        private const float RowHeight = 34f;
        private const float RowGap = 6f;

        private TextEntity<WorldSelectSceneData> _title = null!;
        private SimpleLabel _emptyLabel = null!;
        private LightTextButton<WorldSelectSceneData> _back = null!;
        private LightTextButton<WorldSelectSceneData> _delete = null!;
        private LightTextButton<WorldSelectSceneData> _load = null!;
        private LightTextButton<WorldSelectSceneData> _prevPage = null!;
        private LightTextButton<WorldSelectSceneData> _nextPage = null!;
        private readonly List<LightTextButton<WorldSelectSceneData>> _pageTabs = [];
        private readonly List<SaveEntryRow> _rows = [];

        private readonly List<WorldSettings> _worlds = [];
        private int _pageIndex;
        private int _selectedIndex = -1;
        private bool _interactionLocked;
        private bool _dirtyRows = true;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            var surf = this.SceneData.SurfaceManager.Default;

            this.AddInstance(this._title = new TextEntity<WorldSelectSceneData>(MenuLocalization.UIWorldsTitle)
            {
                Surface = surf,
                Centre = new vec2(400, 80),
                Scale = 1.25f,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                ShadowOffset = vec2.One * 2f
            });

            this.AddInstance(this._emptyLabel = new SimpleLabel(MenuLocalization.UIWorldsEmpty)
            {
                Surface = surf,
                Centre = new vec2(400, 230),
                Scale = 0.9f,
                Color = col.Silver
            });

            this.AddInstance(this._back = new LightTextButton<WorldSelectSceneData>(MenuLocalization.UIBack)
            {
                Surface = surf,
                Centre = new vec2(110, 80),
                Scale = 0.95f
            });
            this._back.LeftClick += this.BackToMenu;

            this.AddInstance(this._delete = new LightTextButton<WorldSelectSceneData>(MenuLocalization.UIWorldsDelete)
            {
                Surface = surf,
                Centre = new vec2(260, 420),
                Scale = 0.95f
            });
            this._delete.LeftClick += this.DeleteSelected;

            this.AddInstance(this._load = new LightTextButton<WorldSelectSceneData>(MenuLocalization.UIWorldsLoad)
            {
                Surface = surf,
                Centre = new vec2(540, 420),
                Scale = 0.95f
            });
            this._load.LeftClick += this.LoadSelected;

            this.AddInstance(this._prevPage = new LightTextButton<WorldSelectSceneData>(MenuLocalization.UIWorldsPrevPage)
            {
                Surface = surf,
                Centre = new vec2(120, 370),
                Scale = 0.85f
            });
            this._prevPage.LeftClick += (_, _) => this.ChangePage(-1);

            this.AddInstance(this._nextPage = new LightTextButton<WorldSelectSceneData>(MenuLocalization.UIWorldsNextPage)
            {
                Surface = surf,
                Centre = new vec2(680, 370),
                Scale = 0.85f
            });
            this._nextPage.LeftClick += (_, _) => this.ChangePage(1);

            float listLeft = 80f;
            float listTop = 130f;
            float listWidth = 640f;
            vec2 rowSize = new(listWidth, RowHeight);
            for (int i = 0; i < ItemsPerPage; i++)
            {
                float y = listTop + i * (RowHeight + RowGap);
                var row = new SaveEntryRow(this, new vec2(listLeft, y), rowSize)
                {
                    Surface = surf
                };
                this._rows.Add(row);
                this.AddInstance(row);
            }

            float tabSpacing = 28f;
            float tabStartX = 400f - tabSpacing * (PageCount - 1) / 2f;
            for (int i = 0; i < PageCount; i++)
            {
                var tab = new LightTextButton<WorldSelectSceneData>((i + 1).ToString())
                {
                    Surface = surf,
                    Centre = new vec2(tabStartX + i * tabSpacing, 370),
                    Scale = 0.75f
                };
                int index = i;
                tab.LeftClick += (_, _) => this.SetPage(index);
                this._pageTabs.Add(tab);
                this.AddInstance(tab);
            }

            this.ReloadWorlds();
        }

        public override void Update(IFrameEventArgs args)
        {
            if (this._dirtyRows)
            {
                this._dirtyRows = false;
                this.RefreshRows();
            }

            for (int i = 0; i < _pageTabs.Count; i++)
            {
                var tab = _pageTabs[i];
                bool isCurrent = i == _pageIndex;
                tab.MouseOffTextColor = isCurrent ? col.Gold : col.Silver;
                tab.MouseOnTextColor = col.White;
                tab.Scale = isCurrent ? 0.85f : 0.75f;
            }
        }

        private void ReloadWorlds()
        {
            this._worlds.Clear();
            this._worlds.AddRange(LoadWorlds());
            int maxPageIndex = Math.Max(0, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage) - 1);
            this._pageIndex = Math.Min(this._pageIndex, Math.Min(maxPageIndex, PageCount - 1));
            this._dirtyRows = true;
        }

        private static List<WorldSettings> LoadWorlds()
        {
            string root = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory);
            if (!Directory.Exists(root))
            {
                return [];
            }
            return WorldSettings.GetAllWorldSettings()
                .OrderByDescending(w => w.LastSave)
                .ToList();
        }

        private void RefreshRows()
        {
            int startIndex = this._pageIndex * ItemsPerPage;
            for (int i = 0; i < this._rows.Count; i++)
            {
                int worldIndex = startIndex + i;
                if (worldIndex < this._worlds.Count)
                {
                    this._rows[i].SetData(worldIndex, this._worlds[worldIndex]);
                }
                else
                {
                    this._rows[i].SetData(-1, null);
                }
            }

            this._emptyLabel.Visible = this._worlds.Count == 0;
        }

        private void ChangePage(int delta)
        {
            if (this._interactionLocked) return;
            this._pageIndex += delta;
            if (this._pageIndex < 0) this._pageIndex = PageCount - 1;
            if (this._pageIndex >= PageCount) this._pageIndex = 0;
            this._dirtyRows = true;
        }

        private void SetPage(int index)
        {
            if (this._interactionLocked) return;
            if (index < 0 || index >= PageCount) return;
            if (this._pageIndex == index) return;
            this._pageIndex = index;
            this._dirtyRows = true;
        }

        private void SelectWorld(int worldIndex)
        {
            if (this._interactionLocked) return;
            if (worldIndex < 0 || worldIndex >= this._worlds.Count) return;
            this._selectedIndex = worldIndex;
            Sounds.UIMenuTextClick.Play();
        }

        private void DeleteSelected(IGameObject sender, IGameEventArgs args)
        {
            if (this._interactionLocked) return;
            if (this._selectedIndex < 0 || this._selectedIndex >= this._worlds.Count) return;

            WorldSettings settings = this._worlds[this._selectedIndex];
            string targetPath = Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, settings.DirectoryName);
            try
            {
                if (Directory.Exists(targetPath))
                {
                    Directory.Delete(targetPath, true);
                }
            }
            catch
            {
                return;
            }

            if (GlobalProfile.Instance.LastPlayedWorld == settings.DirectoryName)
            {
                GlobalProfile.Instance.LastPlayedWorld = string.Empty;
                GlobalProfile.SaveInstance();
            }

            this._selectedIndex = -1;
            this.ReloadWorlds();
        }

        private void LoadSelected(IGameObject sender, IGameEventArgs args)
        {
            if (this._interactionLocked) return;
            if (this._selectedIndex < 0 || this._selectedIndex >= this._worlds.Count) return;

            this._interactionLocked = true;
            this._back.InteractEnabled = false;
            this._delete.InteractEnabled = false;
            this._load.InteractEnabled = false;
            this._prevPage.InteractEnabled = false;
            this._nextPage.InteractEnabled = false;
            foreach (var tab in this._pageTabs) tab.InteractEnabled = false;

            WorldSettings settings = this._worlds[this._selectedIndex];
            Sounds.UIMenuTextClick.Play();

            World? world = null!;
            Exception? loadException = null;
            Task.Run(() =>
            {
#if !DEBUG
                try
                {
#endif
                    world = new World(settings.DirectoryName);
#if !DEBUG
                }
                catch (Exception ex)
                {
                    loadException = ex;
                }
#endif
            });

            var em = this.SceneData.EasingManager;
            em.Create(30f, 1.0f, 0.0f)
              .Run(s => GameStates.Global.GameSettings.MasterAlpha = s)
              .RunAfterDestroyed((_, _) =>
              {
                  sender.RunWhen(_ => world != null, () =>
                  {
                      GlobalProfile.Instance.LastPlayedWorld = settings.DirectoryName;
                      GlobalProfile.SaveInstance();
                      GameStates.ChangeScene(new WorldScene(world));
                  });
                  sender.RunWhen(_ => loadException != null, () =>
                  {
                      throw loadException!;
                  });
              });
        }

        private void BackToMenu(IGameObject sender, IGameEventArgs args)
        {
            this._interactionLocked = true;
            this._back.InteractEnabled = false;
            this._delete.InteractEnabled = false;
            this._load.InteractEnabled = false;
            this._prevPage.InteractEnabled = false;
            this._nextPage.InteractEnabled = false;
            foreach (var tab in this._pageTabs) tab.InteractEnabled = false;

            DynamicSong ins = null!;
            var em = sender.SceneData.EasingManager;
            Task g = Task.Run(() =>
            {
                DynamicSongFactory introMusicFactory = new(Musics.MusicHeavenAwaits);
                ins = introMusicFactory.CreateInstance();
                ins.SetPosition(41180f);
                ins.Volume = 0.0f;
                ins.Play();
            });

            em.Create(30f, 1.0f, 0.0f)
              .Run(s => GameStates.Global.GameSettings.MasterAlpha = s)
              .RunAfterDestroyed((_, _) =>
              {
                  sender.RunWhen(_ => g.IsCompleted, () =>
                  {
                      ins.SetPosition(41740f);
                      em.Create(20f, 0.0f, 1.0f)
                        .Run(s => ins.Volume = s)
                        .RunAfterDestroyed((_, _) =>
                            GameStates.ChangeScene(new UIScene(new UISceneMusic(ins))));
                    });
              });
        }

        private sealed class SimpleLabel : GameEntity<WorldSelectSceneData>
        {
            public SimpleLabel(string text)
            {
                this.Text = text;
            }

            public string Text { get; set; }
            public vec2 Centre { get; set; } = vec2.Zero;
            public float Scale { get; set; } = 1.0f;
            public col Color { get; set; } = col.White;
            public bool Visible { get; set; } = true;

            public override void Draw(IFrameEventArgs args)
            {
                if (!this.Visible || string.IsNullOrEmpty(this.Text)) return;
                var spb = GameStates.Global.SpriteBatch;
                var font = Fonts.Unifont;
                vec2 size = font.MeasureString(this.Text) * this.Scale;
                spb.DrawString(
                    font,
                    this.Text,
                    this.Centre,
                    this.Color,
                    0.0f,
                    size / 2f,
                    this.Scale,
                    SpriteEffects.None,
                    0.2f
                );
            }

            public override void Update(IFrameEventArgs args)
            {
            }
        }

        private sealed class SaveEntryRow : GameEntity<WorldSelectSceneData>
        {
            private readonly Controls _owner;
            private readonly vec2 _position;
            private readonly vec2 _size;
            private int _worldIndex = -1;
            private WorldSettings? _settings;

            public SaveEntryRow(Controls owner, vec2 position, vec2 size)
            {
                this._owner = owner;
                this._position = position;
                this._size = size;
            }

            public void SetData(int worldIndex, WorldSettings? settings)
            {
                this._worldIndex = worldIndex;
                this._settings = settings;
            }

            public override void Update(IFrameEventArgs args)
            {
                if (this._settings == null || this._owner._interactionLocked) return;
                vec2 mouseLoc = this.Surface.GetMouseXY();
                rect r = new(this._position, this._size);
                if (r.Contains(mouseLoc) && MouseSystem.IsLeftClick())
                {
                    this._owner.SelectWorld(this._worldIndex);
                }
            }

            public override void Draw(IFrameEventArgs args)
            {
                if (this._settings == null) return;

                rect r = new(this._position, this._size);
                float splitX = r.Left + r.Size.X * 0.6f;
                float borderWidth = this._owner._selectedIndex == this._worldIndex ? 3f : 1f;
                col borderColor = this._owner._selectedIndex == this._worldIndex ? col.Gold : col.White;

                DrawingUtil.DrawLine(new vec2(r.Left, r.Top), new vec2(r.Right, r.Top), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(r.Left, r.Bottom), new vec2(r.Right, r.Bottom), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(r.Left, r.Top), new vec2(r.Left, r.Bottom), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(r.Right, r.Top), new vec2(r.Right, r.Bottom), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(splitX, r.Top), new vec2(splitX, r.Bottom), 1f, col.Silver, 0.3f, Textures.PixUnit);

                string name = string.IsNullOrWhiteSpace(this._settings.DisplayName)
                    ? this._settings.DirectoryName
                    : this._settings.DisplayName;
                string time = FormatLastSave(this._settings.LastSave);

                var spb = GameStates.Global.SpriteBatch;
                var font = Fonts.Unifont;
                float scale = 0.85f;

                vec2 nameCenter = new vec2((r.Left + splitX) / 2f, r.Centre.Y);
                vec2 nameSize = font.MeasureString(name) * scale;
                spb.DrawString(font, name, nameCenter, col.White, 0.0f, nameSize / 2f, scale, SpriteEffects.None, 0.31f);

                vec2 timeCenter = new vec2((splitX + r.Right) / 2f, r.Centre.Y);
                vec2 timeSize = font.MeasureString(time) * scale;
                spb.DrawString(font, time, timeCenter, col.Silver, 0.0f, timeSize / 2f, scale, SpriteEffects.None, 0.31f);
            }

            private static string FormatLastSave(TimeSpan lastSave)
            {
                if (lastSave == TimeSpan.Zero)
                {
                    return "-";
                }
                DateTime utc = new(lastSave.Ticks, DateTimeKind.Utc);
                return utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm");
            }
        }
    }

    private record UISceneMusic(DynamicSong BackgroundMusic) : IBackgroundMusicData;

    public WorldSelectScene()
    {
        this.Data = new WorldSelectSceneData();
        this.Data.EasingManager.Create(30f, 0f, 1f)
            .Run(s => GameStates.Global.GameSettings.MasterAlpha = s);
    }
}
