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
            this.Default.BackgroundColor = new col(0.4f, 0.65f, 0.45f);
        }
    }

    public sealed class WorldSelectSceneData : SceneData<WorldSelectSurfaceManager, ComponentManager<WorldSelectSceneData>>
    {
        public Controls Controls { get; } = new();
    }

    public sealed class Controls : GameObject<WorldSelectSceneData>
    {
        private const int ItemsPerPage = 5;
        private const float RowHeight = 36f;
        private const float SelectedRowHeight = 48f;
        private const float RowGap = 8f;

        private TextEntity<WorldSelectSceneData> _title = null!;
        private SimpleLabel _emptyLabel = null!;
        private SimpleLabel _pageIndicator = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _back = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _delete = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _load = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _prevPage = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _nextPage = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _firstPage = null!;
        private VertexButton<EmptyControlData, WorldSelectSceneData> _lastPage = null!;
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
                Centre = new vec2(400, 60),
                Scale = 1.25f,
                Color = col.White,
                ShadowColor = new col(0.1f, 0.1f, 0.1f, 1f),
                ShadowOffset = vec2.One * 2f
            });

            this.AddInstance(this._emptyLabel = new SimpleLabel(MenuLocalization.UIWorldsEmpty)
            {
                Surface = surf,
                Centre = new vec2(400, 230),
                Scale = 0.9f,
                Color = col.White
            });

            this.AddInstance(this._pageIndicator = new SimpleLabel("1/1")
            {
                Surface = surf,
                Centre = new vec2(400, 100),
                Scale = 0.85f,
                Color = col.White
            });

            this.AddInstance(this._delete = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.05f, 0.87f),
                surf.XY(0.05f, 0.95f),
                surf.XY(0.30f, 0.95f),
                surf.XY(0.31f, 0.87f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIWorldsDelete,
                Scale = 0.8f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._delete.LeftClick += this.DeleteSelected;

            this.AddInstance(this._load = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.32f, 0.83f),
                surf.XY(0.31f, 0.95f),
                surf.XY(0.69f, 0.95f),
                surf.XY(0.68f, 0.83f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIWorldsLoad,
                Scale = 1.1f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._load.LeftClick += this.LoadSelected;

            this.AddInstance(this._back = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.69f, 0.87f),
                surf.XY(0.70f, 0.95f),
                surf.XY(0.95f, 0.95f),
                surf.XY(0.95f, 0.87f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIBack,
                Scale = 0.8f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._back.LeftClick += this.BackToMenu;

            this.AddInstance(this._firstPage = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.05f, 0.19f),
                surf.XY(0.05f, 0.27f),
                surf.XY(0.15f, 0.27f),
                surf.XY(0.15f, 0.19f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIWorldsFirstPage,
                Scale = 0.75f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._firstPage.LeftClick += (_, _) => this.SetPage(0);

            this.AddInstance(this._prevPage = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.17f, 0.19f),
                surf.XY(0.17f, 0.27f),
                surf.XY(0.27f, 0.27f),
                surf.XY(0.27f, 0.19f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIWorldsPrevPage,
                Scale = 0.75f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._prevPage.LeftClick += (_, _) => this.ChangePage(-1);

            this.AddInstance(this._nextPage = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.73f, 0.19f),
                surf.XY(0.73f, 0.27f),
                surf.XY(0.83f, 0.27f),
                surf.XY(0.83f, 0.19f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIWorldsNextPage,
                Scale = 0.75f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._nextPage.LeftClick += (_, _) => this.ChangePage(1);

            this.AddInstance(this._lastPage = new VertexButton<EmptyControlData, WorldSelectSceneData>([
                surf.XY(0.85f, 0.19f),
                surf.XY(0.85f, 0.27f),
                surf.XY(0.95f, 0.27f),
                surf.XY(0.95f, 0.19f)
            ])
            {
                Surface = surf,
                Text = MenuLocalization.UIWorldsLastPage,
                Scale = 0.75f,
                Color = col.White,
                BackgroundColor = col.Black,
                DefaultBoundColor = new col(0.6f, 0.5f, 0.2f),
                MouseOnBoundColor = new col(1.0f, 0.8f, 0.3f),
                ClickedBoundColor = new col(1.0f, 1.0f, 0.5f)
            });
            this._lastPage.LeftClick += (_, _) =>
            {
                int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
                this.SetPage(totalPages - 1);
            };

            float listLeft = 40f;
            float listTop = 150f;
            float listWidth = 720f;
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

            this.ReloadWorlds();
        }

        public override void Update(IFrameEventArgs args)
        {
            if (this._dirtyRows)
            {
                this._dirtyRows = false;
                this.RefreshRows();
            }

            // Update page indicator
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
            this._pageIndicator.Text = $"{this._pageIndex + 1}/{totalPages}";
            this._pageIndicator.Visible = this._worlds.Count > 0;

            // Update button text colors based on hover
            col normalColor = col.White;
            col hoverColor = new col(1.0f, 0.9f, 0.3f);

            this._delete.Color = this._delete.MouseHover ? hoverColor : normalColor;
            this._load.Color = this._load.MouseHover ? hoverColor : normalColor;
            this._back.Color = this._back.MouseHover ? hoverColor : normalColor;
            this._firstPage.Color = this._firstPage.MouseHover ? hoverColor : normalColor;
            this._prevPage.Color = this._prevPage.MouseHover ? hoverColor : normalColor;
            this._nextPage.Color = this._nextPage.MouseHover ? hoverColor : normalColor;
            this._lastPage.Color = this._lastPage.MouseHover ? hoverColor : normalColor;

            // Update row positions dynamically based on selection
            int startIndex = this._pageIndex * ItemsPerPage;
            float currentY = 150f;

            for (int i = 0; i < this._rows.Count; i++)
            {
                int worldIndex = startIndex + i;
                bool isSelected = worldIndex == this._selectedIndex && worldIndex >= 0;
                float rowHeight = isSelected ? SelectedRowHeight : RowHeight;

                this._rows[i].UpdatePositionAndSize(new vec2(40f, currentY), new vec2(720f, rowHeight));
                currentY += rowHeight + RowGap;
            }
        }

        private void ReloadWorlds()
        {
            this._worlds.Clear();
            this._worlds.AddRange(LoadWorlds());
            int maxPageIndex = Math.Max(0, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage) - 1);
            this._pageIndex = Math.Min(this._pageIndex, maxPageIndex);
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
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
            this._pageIndex += delta;
            if (this._pageIndex < 0) this._pageIndex = totalPages - 1;
            if (this._pageIndex >= totalPages) this._pageIndex = 0;
            this._dirtyRows = true;
        }

        private void SetPage(int index)
        {
            if (this._interactionLocked) return;
            int totalPages = Math.Max(1, (int)Math.Ceiling(this._worlds.Count / (float)ItemsPerPage));
            if (index < 0 || index >= totalPages) return;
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
            this._firstPage.InteractEnabled = false;
            this._lastPage.InteractEnabled = false;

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
            this._firstPage.InteractEnabled = false;
            this._lastPage.InteractEnabled = false;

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
            private vec2 _position;
            private vec2 _size;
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

            public void UpdatePositionAndSize(vec2 position, vec2 size)
            {
                this._position = position;
                this._size = size;
            }

            public override void Update(IFrameEventArgs args)
            {
                if (this._settings is null || this._owner._interactionLocked) return;
                vec2 mouseLoc = this.Surface.GetMouseXY();
                rect r = new(this._position, this._size);
                if (r.Contains(mouseLoc) && MouseSystem.IsLeftClick())
                {
                    this._owner.SelectWorld(this._worldIndex);
                }
            }

            public override void Draw(IFrameEventArgs args)
            {
                if (this._settings is null) return;

                rect r = new(this._position, this._size);
                float splitX = r.Left + r.Size.X * 0.6f;
                float borderWidth = this._owner._selectedIndex == this._worldIndex ? 3f : 1f;
                col borderColor = this._owner._selectedIndex == this._worldIndex ? col.Gold : col.White;
                col backgroundColor = this._owner._selectedIndex == this._worldIndex
                    ? new col(0.5f, 0.35f, 0.2f)
                    : new col(0.4f, 0.28f, 0.15f);

                var spb = GameStates.Global.SpriteBatch;
                spb.Draw(Textures.PixUnit, r, backgroundColor);

                DrawingUtil.DrawLine(new vec2(r.Left, r.Top), new vec2(r.Right, r.Top), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(r.Left, r.Bottom), new vec2(r.Right, r.Bottom), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(r.Left, r.Top), new vec2(r.Left, r.Bottom), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(r.Right, r.Top), new vec2(r.Right, r.Bottom), borderWidth, borderColor, 0.3f, Textures.PixUnit);
                DrawingUtil.DrawLine(new vec2(splitX, r.Top), new vec2(splitX, r.Bottom), 1f, col.Silver, 0.3f, Textures.PixUnit);

                string name = string.IsNullOrWhiteSpace(this._settings.DisplayName)
                    ? this._settings.DirectoryName
                    : this._settings.DisplayName;
                string time = FormatLastSave(this._settings.LastSave);

                var font = Fonts.Unifont;
                bool isSelected = this._owner._selectedIndex == this._worldIndex;
                float scale = isSelected ? 1.0f : 0.85f;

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
