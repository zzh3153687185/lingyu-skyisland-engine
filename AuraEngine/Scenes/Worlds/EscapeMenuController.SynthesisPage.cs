using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Slots;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public partial class EscapeMenuController
    {
        internal class SynthesisPage : EscapePage
        {
            // Reference resolution for scaling (matching UIScene)
            private const float REF_WIDTH = 800f;
            private const float REF_HEIGHT = 480f;

            // Column layout percentages
            private const float LEFT_COL_START = 0.025f;
            private const float LEFT_COL_WIDTH = 0.28f;
            private const float MIDDLE_COL_START = 0.32f;
            private const float MIDDLE_COL_WIDTH = 0.36f;
            private const float RIGHT_COL_START = 0.695f;
            private const float RIGHT_COL_WIDTH = 0.28f;

            // Vertical layout
            private const float TITLE_Y = 0.08f;
            private const float LABEL_Y = 0.16f;
            private const float SEARCH_Y = 0.24f;
            private const float GRID_START_Y = 0.32f;
            private const float GRID_HEIGHT = 0.50f;
            private const float TOOLBAR_Y = 0.88f;

            // Grid configuration
            private const int ITEM_GRID_COLS = 4;
            private const int ITEM_GRID_ROWS = 4;
            private const int RECIPE_VISIBLE_COUNT = 5;

            // Base scales
            private const float BASE_TITLE_SCALE = 1.25f;
            private const float BASE_LABEL_SCALE = 0.8f;
            private const float BASE_BUTTON_SCALE = 0.9f;

            // Filter mode
            private enum FilterMode { AllRecipes, AvailableOnly }
            private FilterMode _filterMode = FilterMode.AllRecipes;

            // UI Components
            private TextEntity<IWorldSceneData> _title = null!;
            private TextEntity<IWorldSceneData> _leftArrow = null!;
            private TextEntity<IWorldSceneData> _rightArrow = null!;

            private InputBox _materialSearchBox = null!;
            private InputBox _productSearchBox = null!;

            private ItemGridView _materialGrid = null!;
            private ItemGridView _productGrid = null!;
            private RecipeListView _recipeList = null!;

            private LightTextButton<IWorldSceneData> _filterToggle = null!;
            private LightTextButton<IWorldSceneData> _craftButton = null!;
            private LightTextButton<IWorldSceneData> _closeButton = null!;

            // Data
            private List<ItemEntry> _allItems = [];
            private List<ItemEntry> _filteredMaterialItems = [];
            private List<ItemEntry> _filteredProductItems = [];
            private ItemEntry? _selectedMaterial = null;
            private ItemEntry? _selectedProduct = null;
            private IRecipeInfo? _selectedRecipe = null;
            private IRecipeManager _recipeManager = null!;

            // Animation state
            private float _slideProgress = 0f;
            private bool _slidingIn = true;
            private bool _slidingOut = false;

            // Tooltip overlay
            private TooltipOverlay _tooltipOverlay = null!;

            private vec2 _oldResolution = vec2.Zero;

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;

                // Load recipe manager
                this._recipeManager = StaticTable.GetRecipeManager(RecipeType.CraftingTable.ToString());

                // Load all items
                LoadAllItems();

                // Title
                this._title = new TextEntity<IWorldSceneData>
                {
                    Surface = surf,
                    Text = MenuLocalization.UISynthesisTitle,
                    Scale = BASE_TITLE_SCALE,
                    Color = col.White,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One * 1.5f,
                    Depth = 0.1f,
                };
                this.AddInstance(this._title);

                // Arrows between columns
                this._leftArrow = new TextEntity<IWorldSceneData>
                {
                    Surface = surf,
                    Text = MenuLocalization.UISynthesisArrow,
                    Scale = BASE_LABEL_SCALE * 1.5f,
                    Color = col.Silver,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One,
                    Depth = 0.1f,
                };
                this.AddInstance(this._leftArrow);

                this._rightArrow = new TextEntity<IWorldSceneData>
                {
                    Surface = surf,
                    Text = MenuLocalization.UISynthesisArrow,
                    Scale = BASE_LABEL_SCALE * 1.5f,
                    Color = col.Silver,
                    ShadowColor = col.Black,
                    ShadowOffset = vec2.One,
                    Depth = 0.1f,
                };
                this.AddInstance(this._rightArrow);

                // Search boxes - need to set Bound during init (it's init-only)
                // We'll set initial bounds and update them in layout
                float initialSearchWidth = 150f;
                float initialSearchHeight = 28f;

                this._materialSearchBox = new InputBox
                {
                    Surface = surf,
                    Text = string.Empty,
                    Scale = 0.7f,
                    Color = col.White,
                    Depth = 0.1f,
                    Bound = new rect(0, 0, initialSearchWidth, initialSearchHeight),
                };
                this.AddInstance(this._materialSearchBox);

                this._productSearchBox = new InputBox
                {
                    Surface = surf,
                    Text = string.Empty,
                    Scale = 0.7f,
                    Color = col.White,
                    Depth = 0.1f,
                    Bound = new rect(0, 0, initialSearchWidth, initialSearchHeight),
                };
                this.AddInstance(this._productSearchBox);

                // Item grids
                this._materialGrid = new ItemGridView(this.SceneData, ITEM_GRID_COLS, ITEM_GRID_ROWS)
                {
                    Surface = surf,
                };
                this._materialGrid.ItemClicked += OnMaterialItemClicked;
                this._materialGrid.ItemHovered += OnItemHovered;
                this.AddInstance(this._materialGrid);

                this._productGrid = new ItemGridView(this.SceneData, ITEM_GRID_COLS, ITEM_GRID_ROWS)
                {
                    Surface = surf,
                };
                this._productGrid.ItemClicked += OnProductItemClicked;
                this._productGrid.ItemHovered += OnItemHovered;
                this.AddInstance(this._productGrid);

                // Recipe list
                this._recipeList = new RecipeListView(this.SceneData, RECIPE_VISIBLE_COUNT)
                {
                    Surface = surf,
                };
                this._recipeList.RecipeSelected += OnRecipeSelected;
                this.AddInstance(this._recipeList);

                // Filter toggle button
                this._filterToggle = new LightTextButton<IWorldSceneData>(MenuLocalization.UISynthesisAllRecipes)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 0.8f,
                };
                this._filterToggle.LeftClick += (_, _) => ToggleFilter();
                this.AddInstance(this._filterToggle);

                // Craft button
                this._craftButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISynthesisCraft)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE,
                };
                this._craftButton.LeftClick += (_, _) => ExecuteCraft();
                this.AddInstance(this._craftButton);

                // Close button
                this._closeButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISynthesisClose)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE,
                };
                this._closeButton.LeftClick += (_, args) => this.MoveBack(new FrameEventArgs(args.SceneTime, 0f));
                this.AddInstance(this._closeButton);

                // Tooltip overlay (added last so it draws on top)
                this._tooltipOverlay = new TooltipOverlay
                {
                    Surface = surf,
                };
                this.AddInstance(this._tooltipOverlay);

                // Initialize data
                this._filteredMaterialItems = [.. this._allItems];
                this._filteredProductItems = [.. this._allItems];
                this._materialGrid.SetItems(this._filteredMaterialItems);
                this._productGrid.SetItems(this._filteredProductItems);

                RefreshRecipes();

                // Enable text input for search boxes
                InputMethodManager.Instance.OpenInputMethod();
            }

            private void LoadAllItems()
            {
                this._allItems.Clear();
                var idTable = this.SceneData.SyncInteractManager.IdTable;

                // Get all registered items from the ID table
                // This iterates through all registered item IDs
                for (ushort id = 1; id < ushort.MaxValue; id++)
                {
                    try
                    {
                        var item = idTable.GetItem(id);
                        if (item != null)
                        {
                            this._allItems.Add(new ItemEntry
                            {
                                ItemId = id,
                                Template = item,
                                NamespaceIdentifier = item.NamespaceIdentifier,
                            });
                        }
                    }
                    catch
                    {
                        // No more items registered
                        break;
                    }
                }
            }

            private void OnMaterialItemClicked(ItemEntry item)
            {
                if (this._selectedMaterial == item)
                {
                    this._selectedMaterial = null;
                    this._materialGrid.SelectedItem = null;
                }
                else
                {
                    this._selectedMaterial = item;
                    this._materialGrid.SelectedItem = item;
                }
                RefreshRecipes();
            }

            private void OnProductItemClicked(ItemEntry item)
            {
                if (this._selectedProduct == item)
                {
                    this._selectedProduct = null;
                    this._productGrid.SelectedItem = null;
                }
                else
                {
                    this._selectedProduct = item;
                    this._productGrid.SelectedItem = item;
                }
                RefreshRecipes();
            }

            private void OnItemHovered(ItemEntry? item)
            {
                this._tooltipOverlay.SetTooltip(item?.Template?.NamespaceIdentifier);
            }

            private void OnRecipeSelected(IRecipeInfo? recipe)
            {
                this._selectedRecipe = recipe;
            }

            private void ToggleFilter()
            {
                this._filterMode = this._filterMode == FilterMode.AllRecipes
                    ? FilterMode.AvailableOnly
                    : FilterMode.AllRecipes;

                this._filterToggle.Text = this._filterMode == FilterMode.AllRecipes
                    ? MenuLocalization.UISynthesisAllRecipes
                    : MenuLocalization.UISynthesisAvailableOnly;

                RefreshRecipes();
            }

            private void RefreshRecipes()
            {
                IEnumerable<IRecipeInfo> recipes;

                if (this._selectedMaterial != null && this._selectedProduct != null)
                {
                    var byMaterial = this._recipeManager.GetRecipeByMaterial(this._selectedMaterial.NamespaceIdentifier);
                    var byResult = this._recipeManager.GetRecipeByResult(this._selectedProduct.NamespaceIdentifier);
                    recipes = byMaterial.Intersect(byResult);
                }
                else if (this._selectedMaterial != null)
                {
                    recipes = this._recipeManager.GetRecipeByMaterial(this._selectedMaterial.NamespaceIdentifier);
                }
                else if (this._selectedProduct != null)
                {
                    recipes = this._recipeManager.GetRecipeByResult(this._selectedProduct.NamespaceIdentifier);
                }
                else
                {
                    recipes = this._recipeManager.GetAllRecipes();
                }

                if (this._filterMode == FilterMode.AvailableOnly)
                {
                    recipes = recipes.Where(r => CanCraftRecipe(r));
                }

                this._recipeList.SetRecipes(recipes.ToList(), this.SceneData.SyncInteractManager.IdTable);
                this._selectedRecipe = null;
            }

            private bool CanCraftRecipe(IRecipeInfo recipe)
            {
                // TODO: Implement actual inventory check when player inventory is accessible
                // For now, return true to allow all recipes
                return true;
            }

            private void ExecuteCraft()
            {
                if (this._selectedRecipe == null) return;
                if (!CanCraftRecipe(this._selectedRecipe)) return;

                // TODO: Implement actual crafting logic
                // 1. Consume materials from inventory
                // 2. Add products to inventory
                // 3. Refresh recipe availability

                RefreshRecipes();
            }

            private void FilterMaterialItems(string searchText)
            {
                if (string.IsNullOrWhiteSpace(searchText))
                {
                    this._filteredMaterialItems = [.. this._allItems];
                }
                else
                {
                    this._filteredMaterialItems = this._allItems
                        .Where(i => i.NamespaceIdentifier.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }
                this._materialGrid.SetItems(this._filteredMaterialItems);
            }

            private void FilterProductItems(string searchText)
            {
                if (string.IsNullOrWhiteSpace(searchText))
                {
                    this._filteredProductItems = [.. this._allItems];
                }
                else
                {
                    this._filteredProductItems = this._allItems
                        .Where(i => i.NamespaceIdentifier.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }
                this._productGrid.SetItems(this._filteredProductItems);
            }

            private string _lastMaterialSearch = string.Empty;
            private string _lastProductSearch = string.Empty;

            public override void Update(IFrameEventArgs args)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                vec2 resolution = surf.XY(1f, 1f);

                if (resolution != this._oldResolution)
                {
                    ResetPage(resolution);
                }

                // Handle slide animations
                if (this._slidingIn)
                {
                    this._slideProgress = Lerp(this._slideProgress, 1f, args.TimeElapsed * 0.15f);
                    UpdateSlidePositions(resolution);

                    if (this._slideProgress > 0.95f)
                    {
                        this._slidingIn = false;
                        this._slideProgress = 1f;
                        ResetPage(resolution);
                    }
                    return;
                }

                if (this._slidingOut)
                {
                    this._slideProgress = Lerp(this._slideProgress, 0f, args.TimeElapsed * 0.15f);
                    UpdateSlidePositions(resolution);

                    if (this._slideProgress < 0.05f)
                    {
                        // Disable text input when closing
                        InputMethodManager.Instance.CloseInputMethod();
                        this.InstanceDestroy(args);
                    }
                    return;
                }

                // Handle search box changes
                if (this._materialSearchBox.Text != this._lastMaterialSearch)
                {
                    this._lastMaterialSearch = this._materialSearchBox.Text;
                    FilterMaterialItems(this._lastMaterialSearch);
                }

                if (this._productSearchBox.Text != this._lastProductSearch)
                {
                    this._lastProductSearch = this._productSearchBox.Text;
                    FilterProductItems(this._lastProductSearch);
                }

                // Handle keyboard shortcuts
                if (GameStates.KeyInput.OnPress(Keys.Escape))
                {
                    this.MoveBack(args);
                }

                // Update controls (InputBox, etc.)
                base.Update(args);
            }

            private void ResetPage(vec2 resolution)
            {
                this._oldResolution = resolution;
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                float scaleFactor = MathF.Min(resolution.X / REF_WIDTH, resolution.Y / REF_HEIGHT);

                // Title
                this._title.Scale = BASE_TITLE_SCALE * scaleFactor;
                vec2 titleSize = this._title.Font.MeasureString(this._title.Text ?? string.Empty);
                this._title.Anchor = titleSize * 0.5f;
                this._title.Centre = surf.XY(0.5f, TITLE_Y);

                // Arrows between columns (positioned at vertical center of grid area)
                float arrowY = GRID_START_Y + GRID_HEIGHT * 0.5f;
                float leftArrowX = (LEFT_COL_START + LEFT_COL_WIDTH + MIDDLE_COL_START) * 0.5f;
                float rightArrowX = (MIDDLE_COL_START + MIDDLE_COL_WIDTH + RIGHT_COL_START) * 0.5f;

                this._leftArrow.Scale = BASE_LABEL_SCALE * 1.5f * scaleFactor;
                this._leftArrow.Centre = surf.XY(leftArrowX, arrowY);

                this._rightArrow.Scale = BASE_LABEL_SCALE * 1.5f * scaleFactor;
                this._rightArrow.Centre = surf.XY(rightArrowX, arrowY);

                // Search boxes
                float searchBoxWidth = resolution.X * LEFT_COL_WIDTH * 0.9f;
                float searchBoxHeight = 28f * scaleFactor;

                float leftSearchX = resolution.X * LEFT_COL_START + (resolution.X * LEFT_COL_WIDTH - searchBoxWidth) * 0.5f;
                float rightSearchX = resolution.X * RIGHT_COL_START + (resolution.X * RIGHT_COL_WIDTH - searchBoxWidth) * 0.5f;
                float searchY = resolution.Y * SEARCH_Y - searchBoxHeight * 0.5f;

                this._materialSearchBox.Scale = 0.7f * scaleFactor;
                this._materialSearchBox.Bound = new rect(leftSearchX, searchY, searchBoxWidth, searchBoxHeight);

                this._productSearchBox.Scale = 0.7f * scaleFactor;
                this._productSearchBox.Bound = new rect(rightSearchX, searchY, searchBoxWidth, searchBoxHeight);

                // Item grids
                float gridWidth = resolution.X * LEFT_COL_WIDTH * 0.95f;
                float gridHeight = resolution.Y * GRID_HEIGHT;
                float leftGridX = resolution.X * LEFT_COL_START + (resolution.X * LEFT_COL_WIDTH - gridWidth) * 0.5f;
                float rightGridX = resolution.X * RIGHT_COL_START + (resolution.X * RIGHT_COL_WIDTH - gridWidth) * 0.5f;
                float gridY = resolution.Y * GRID_START_Y;

                this._materialGrid.Bounds = new rect(leftGridX, gridY, gridWidth, gridHeight);
                this._materialGrid.ScaleFactor = scaleFactor;

                this._productGrid.Bounds = new rect(rightGridX, gridY, gridWidth, gridHeight);
                this._productGrid.ScaleFactor = scaleFactor;

                // Recipe list
                float recipeWidth = resolution.X * MIDDLE_COL_WIDTH * 0.95f;
                float recipeHeight = resolution.Y * GRID_HEIGHT;
                float recipeX = resolution.X * MIDDLE_COL_START + (resolution.X * MIDDLE_COL_WIDTH - recipeWidth) * 0.5f;

                this._recipeList.Bounds = new rect(recipeX, gridY, recipeWidth, recipeHeight);
                this._recipeList.ScaleFactor = scaleFactor;

                // Filter toggle (above recipe list)
                float middleCenter = MIDDLE_COL_START + MIDDLE_COL_WIDTH * 0.5f;
                this._filterToggle.Scale = BASE_BUTTON_SCALE * 0.8f * scaleFactor;
                this._filterToggle.Centre = surf.XY(middleCenter, SEARCH_Y);

                // Toolbar buttons
                this._craftButton.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._craftButton.Centre = surf.XY(0.4f, TOOLBAR_Y);

                this._closeButton.Scale = BASE_BUTTON_SCALE * scaleFactor;
                this._closeButton.Centre = surf.XY(0.6f, TOOLBAR_Y);
            }

            private void UpdateSlidePositions(vec2 resolution)
            {
                ISurface surf = this.SceneData.SurfaceManager.EscapeUI;
                float offsetY = (1f - this._slideProgress) * resolution.Y;
                float scaleFactor = MathF.Min(resolution.X / REF_WIDTH, resolution.Y / REF_HEIGHT);

                // Everything slides up from bottom
                this._title.Centre = surf.XY(0.5f, TITLE_Y) + new vec2(0, offsetY);

                // Arrows between columns
                float arrowY = GRID_START_Y + GRID_HEIGHT * 0.5f;
                float leftArrowX = (LEFT_COL_START + LEFT_COL_WIDTH + MIDDLE_COL_START) * 0.5f;
                float rightArrowX = (MIDDLE_COL_START + MIDDLE_COL_WIDTH + RIGHT_COL_START) * 0.5f;

                this._leftArrow.Centre = surf.XY(leftArrowX, arrowY) + new vec2(0, offsetY);
                this._rightArrow.Centre = surf.XY(rightArrowX, arrowY) + new vec2(0, offsetY);

                // Search boxes
                float searchBoxWidth = resolution.X * LEFT_COL_WIDTH * 0.9f;
                float searchBoxHeight = 28f * scaleFactor;
                float leftSearchX = resolution.X * LEFT_COL_START + (resolution.X * LEFT_COL_WIDTH - searchBoxWidth) * 0.5f;
                float rightSearchX = resolution.X * RIGHT_COL_START + (resolution.X * RIGHT_COL_WIDTH - searchBoxWidth) * 0.5f;
                float searchY = resolution.Y * SEARCH_Y - searchBoxHeight * 0.5f + offsetY;

                this._materialSearchBox.Bound = new rect(leftSearchX, searchY, searchBoxWidth, searchBoxHeight);
                this._productSearchBox.Bound = new rect(rightSearchX, searchY, searchBoxWidth, searchBoxHeight);

                // Move grids
                float gridWidth = resolution.X * LEFT_COL_WIDTH * 0.95f;
                float gridHeight = resolution.Y * GRID_HEIGHT;
                float leftGridX = resolution.X * LEFT_COL_START + (resolution.X * LEFT_COL_WIDTH - gridWidth) * 0.5f;
                float rightGridX = resolution.X * RIGHT_COL_START + (resolution.X * RIGHT_COL_WIDTH - gridWidth) * 0.5f;
                float gridY = resolution.Y * GRID_START_Y + offsetY;

                this._materialGrid.Bounds = new rect(leftGridX, gridY, gridWidth, gridHeight);
                this._productGrid.Bounds = new rect(rightGridX, gridY, gridWidth, gridHeight);

                float recipeWidth = resolution.X * MIDDLE_COL_WIDTH * 0.95f;
                float recipeHeight = resolution.Y * GRID_HEIGHT;
                float recipeX = resolution.X * MIDDLE_COL_START + (resolution.X * MIDDLE_COL_WIDTH - recipeWidth) * 0.5f;
                this._recipeList.Bounds = new rect(recipeX, gridY, recipeWidth, recipeHeight);

                float middleCenter = MIDDLE_COL_START + MIDDLE_COL_WIDTH * 0.5f;
                this._filterToggle.Centre = surf.XY(middleCenter, SEARCH_Y) + new vec2(0, offsetY);
                this._craftButton.Centre = surf.XY(0.4f, TOOLBAR_Y) + new vec2(0, offsetY);
                this._closeButton.Centre = surf.XY(0.6f, TOOLBAR_Y) + new vec2(0, offsetY);
            }

            public override void Activate(IEscapePageActivateArgs args)
            {
                if (args.ActivateType.HasFlag(EscapePageActivateType.NewInstance))
                {
                    this._slidingIn = true;
                    this._slideProgress = 0f;
                }
            }

            public override void MoveBack(IFrameEventArgs args)
            {
                this._slidingOut = true;
            }

            public override void OnResolutionChange(vec2 resolution)
            {
                ResetPage(resolution);
                if (this._slidingIn || this._slidingOut)
                {
                    UpdateSlidePositions(resolution);
                }
            }

            private record FrameEventArgs(float SceneTime, float TimeElapsed) : IFrameEventArgs { }

            #region Inner Classes

            /// <summary>
            /// Overlay for displaying tooltips on hover.
            /// </summary>
            private class TooltipOverlay : GameEntity<IWorldSceneData>
            {
                private string? _tooltipText;

                public void SetTooltip(string? text)
                {
                    this._tooltipText = text;
                }

                public override void Update(IFrameEventArgs args)
                {
                    // No update needed
                }

                public override void Draw(IFrameEventArgs args)
                {
                    if (string.IsNullOrEmpty(this._tooltipText)) return;

                    var spb = GameStates.Global.SpriteBatch;
                    vec2 mousePos = MouseSystem.RawPosition;

                    vec2 textSize = Fonts.Unifont.MeasureString(this._tooltipText) * 0.8f;
                    vec2 padding = new vec2(8, 4);
                    rect tooltipRect = new rect(mousePos + new vec2(10, 10), textSize + padding * 2);

                    // Background
                    spb.Draw(Textures.PixUnit, tooltipRect, null, new col(0.1f, 0.1f, 0.1f, 0.9f),
                        0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.95f);

                    // Border
                    DrawingUtil.DrawLine(tooltipRect.TopLeft, tooltipRect.TopRight, 1f, col.White, 0.96f, Textures.PixUnit);
                    DrawingUtil.DrawLine(tooltipRect.TopRight, tooltipRect.BottomRight, 1f, col.White, 0.96f, Textures.PixUnit);
                    DrawingUtil.DrawLine(tooltipRect.BottomRight, tooltipRect.BottomLeft, 1f, col.White, 0.96f, Textures.PixUnit);
                    DrawingUtil.DrawLine(tooltipRect.BottomLeft, tooltipRect.TopLeft, 1f, col.White, 0.96f, Textures.PixUnit);

                    // Text
                    spb.DrawString(Fonts.Unifont, this._tooltipText, tooltipRect.TopLeft + padding,
                        col.White, 0f, vec2.Zero, 0.8f, SpriteEffects.None, 0.97f);
                }
            }

            /// <summary>
            /// Represents an item entry for display in grids.
            /// </summary>
            private class ItemEntry
            {
                public ushort ItemId { get; init; }
                public ItemTemplate Template { get; init; } = null!;
                public string NamespaceIdentifier { get; init; } = string.Empty;
                public Texture2D? Icon => Template?.ItemConfig.Icon;
            }

            /// <summary>
            /// Scrollable grid view for displaying item icons.
            /// </summary>
            private class ItemGridView : GameEntity<IWorldSceneData>
            {
                private readonly int _cols;
                private readonly int _rows;
                private readonly int _visibleCount;
                private List<ItemEntry> _items = [];
                private int _scrollOffset = 0;

                public ItemEntry? SelectedItem { get; set; }
                public ItemEntry? HoveredItem { get; private set; }

                public rect Bounds { get; set; }
                public float ScaleFactor { get; set; } = 1f;

                public event Action<ItemEntry>? ItemClicked;
                public event Action<ItemEntry?>? ItemHovered;

                private readonly IWorldSceneData _sceneData;

                public ItemGridView(IWorldSceneData sceneData, int cols, int rows)
                {
                    this._sceneData = sceneData;
                    this._cols = cols;
                    this._rows = rows;
                    this._visibleCount = cols * rows;
                }

                public void SetItems(List<ItemEntry> items)
                {
                    this._items = items;
                    this._scrollOffset = 0;
                }

                public void ScrollUp()
                {
                    if (this._scrollOffset > 0)
                    {
                        this._scrollOffset -= this._cols;
                        if (this._scrollOffset < 0) this._scrollOffset = 0;
                    }
                }

                public void ScrollDown()
                {
                    int maxOffset = Math.Max(0, this._items.Count - this._visibleCount);
                    if (this._scrollOffset < maxOffset)
                    {
                        this._scrollOffset += this._cols;
                        if (this._scrollOffset > maxOffset) this._scrollOffset = maxOffset;
                    }
                }

                private int TotalPages => (this._items.Count + this._visibleCount - 1) / this._visibleCount;
                private int CurrentPage => this._scrollOffset / this._visibleCount + 1;

                public override void Update(IFrameEventArgs args)
                {
                    vec2 mousePos = MouseSystem.RawPosition;
                    ItemEntry? newHovered = null;

                    if (this.Bounds.Contains(mousePos))
                    {
                        // Handle mouse wheel scrolling
                        int wheel = (int)MouseSystem.MouseWheelDelta;
                        if (wheel > 0) ScrollUp();
                        else if (wheel < 0) ScrollDown();

                        // Find hovered item
                        float slotSize = this.Bounds.Width / this._cols;
                        int column = (int)((mousePos.X - this.Bounds.X) / slotSize);
                        int row = (int)((mousePos.Y - this.Bounds.Y) / slotSize);

                        if (column >= 0 && column < this._cols && row >= 0 && row < this._rows)
                        {
                            int index = this._scrollOffset + row * this._cols + column;
                            if (index >= 0 && index < this._items.Count)
                            {
                                newHovered = this._items[index];

                                if (MouseSystem.IsLeftClick())
                                {
                                    ItemClicked?.Invoke(newHovered);
                                }
                            }
                        }
                    }

                    if (newHovered != this.HoveredItem)
                    {
                        this.HoveredItem = newHovered;
                        ItemHovered?.Invoke(newHovered);
                    }
                }

                public override void Draw(IFrameEventArgs args)
                {
                    var spb = GameStates.Global.SpriteBatch;
                    float slotSize = this.Bounds.Width / this._cols;
                    float iconMargin = 4f * this.ScaleFactor;

                    // Draw background
                    spb.Draw(Textures.PixUnit, this.Bounds, null, new col(0.1f, 0.1f, 0.15f, 0.8f),
                        0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.05f);

                    // Draw items
                    for (int i = 0; i < this._visibleCount && (this._scrollOffset + i) < this._items.Count; i++)
                    {
                        int index = this._scrollOffset + i;
                        var item = this._items[index];

                        int column = i % this._cols;
                        int row = i / this._cols;

                        rect slotRect = new rect(
                            this.Bounds.X + column * slotSize,
                            this.Bounds.Y + row * slotSize,
                            slotSize,
                            slotSize
                        );

                        // Slot background
                        col bgColor = item == this.SelectedItem ? new col(0.4f, 0.6f, 0.3f, 0.8f)
                            : item == this.HoveredItem ? new col(0.35f, 0.5f, 0.8f, 0.8f)
                            : new col(0.2f, 0.3f, 0.5f, 0.6f);

                        spb.Draw(Textures.PixUnit, slotRect, null, bgColor,
                            0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.06f);

                        // Icon
                        if (item.Icon != null)
                        {
                            rect iconRect = new rect(
                                slotRect.TopLeft + vec2.One * iconMargin,
                                slotRect.Size - vec2.One * 2 * iconMargin
                            );
                            spb.Draw(item.Icon, iconRect, null, col.White,
                                0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.07f);
                        }

                        // Border
                        col borderColor = item == this.SelectedItem ? col.Gold : new col(0.4f, 0.6f, 1.0f);
                        DrawingUtil.DrawLine(slotRect.TopLeft, slotRect.TopRight, 1f, borderColor, 0.08f, Textures.PixUnit);
                        DrawingUtil.DrawLine(slotRect.TopRight, slotRect.BottomRight, 1f, borderColor, 0.08f, Textures.PixUnit);
                        DrawingUtil.DrawLine(slotRect.BottomRight, slotRect.BottomLeft, 1f, borderColor, 0.08f, Textures.PixUnit);
                        DrawingUtil.DrawLine(slotRect.BottomLeft, slotRect.TopLeft, 1f, borderColor, 0.08f, Textures.PixUnit);
                    }

                    // Draw scroll indicator
                    if (this._items.Count > this._visibleCount)
                    {
                        string pageText = string.Format(MenuLocalization.UISynthesisPageFormat ?? "{0}/{1}",
                            this.CurrentPage, this.TotalPages);
                        vec2 textSize = Fonts.Unifont.MeasureString(pageText) * 0.6f * this.ScaleFactor;
                        vec2 textPos = new vec2(
                            this.Bounds.X + this.Bounds.Width * 0.5f - textSize.X * 0.5f,
                            this.Bounds.Y + this.Bounds.Height + 5 * this.ScaleFactor
                        );
                        spb.DrawString(Fonts.Unifont, pageText, textPos, col.Silver,
                            0f, vec2.Zero, 0.6f * this.ScaleFactor, SpriteEffects.None, 0.1f);
                    }
                }
            }

            /// <summary>
            /// Scrollable list view for displaying recipes.
            /// </summary>
            private class RecipeListView : GameEntity<IWorldSceneData>
            {
                private readonly int _visibleCount;
                private List<IRecipeInfo> _recipes = [];
                private IIdTables? _idTable;
                private int _scrollOffset = 0;
                private int _selectedIndex = -1;
                private int _hoveredIndex = -1;

                public rect Bounds { get; set; }
                public float ScaleFactor { get; set; } = 1f;

                public event Action<IRecipeInfo?>? RecipeSelected;

                private readonly IWorldSceneData _sceneData;

                public RecipeListView(IWorldSceneData sceneData, int visibleCount)
                {
                    this._sceneData = sceneData;
                    this._visibleCount = visibleCount;
                }

                public void SetRecipes(List<IRecipeInfo> recipes, IIdTables idTable)
                {
                    this._recipes = recipes;
                    this._idTable = idTable;
                    this._scrollOffset = 0;
                    this._selectedIndex = -1;
                }

                public override void Update(IFrameEventArgs args)
                {
                    vec2 mousePos = MouseSystem.RawPosition;
                    this._hoveredIndex = -1;

                    if (this.Bounds.Contains(mousePos))
                    {
                        // Handle scrolling
                        int wheel = (int)MouseSystem.MouseWheelDelta;
                        if (wheel > 0 && this._scrollOffset > 0) this._scrollOffset--;
                        else if (wheel < 0 && this._scrollOffset < Math.Max(0, this._recipes.Count - this._visibleCount))
                            this._scrollOffset++;

                        // Find hovered recipe
                        float rowHeight = this.Bounds.Height / this._visibleCount;
                        int row = (int)((mousePos.Y - this.Bounds.Y) / rowHeight);

                        if (row >= 0 && row < this._visibleCount)
                        {
                            int index = this._scrollOffset + row;
                            if (index >= 0 && index < this._recipes.Count)
                            {
                                this._hoveredIndex = index;

                                if (MouseSystem.IsLeftClick())
                                {
                                    this._selectedIndex = index;
                                    RecipeSelected?.Invoke(this._recipes[index]);
                                }
                            }
                        }
                    }
                }

                public override void Draw(IFrameEventArgs args)
                {
                    var spb = GameStates.Global.SpriteBatch;
                    float rowHeight = this.Bounds.Height / this._visibleCount;

                    // Background
                    spb.Draw(Textures.PixUnit, this.Bounds, null, new col(0.1f, 0.1f, 0.15f, 0.8f),
                        0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.05f);

                    if (this._recipes.Count == 0)
                    {
                        // No recipes message
                        string noRecipesText = MenuLocalization.UISynthesisNoRecipes ?? "No matching recipes";
                        vec2 textSize = Fonts.Unifont.MeasureString(noRecipesText) * 0.7f * this.ScaleFactor;
                        vec2 boundsCenter = new vec2(this.Bounds.X + this.Bounds.Width * 0.5f, this.Bounds.Y + this.Bounds.Height * 0.5f);
                        vec2 textPos = boundsCenter - textSize * 0.5f;
                        spb.DrawString(Fonts.Unifont, noRecipesText, textPos, col.Gray,
                            0f, vec2.Zero, 0.7f * this.ScaleFactor, SpriteEffects.None, 0.1f);
                        return;
                    }

                    // Draw recipes
                    for (int i = 0; i < this._visibleCount && (this._scrollOffset + i) < this._recipes.Count; i++)
                    {
                        int index = this._scrollOffset + i;
                        var recipe = this._recipes[index];

                        rect rowRect = new rect(
                            this.Bounds.X,
                            this.Bounds.Y + i * rowHeight,
                            this.Bounds.Width,
                            rowHeight
                        );

                        // Row background
                        col bgColor = index == this._selectedIndex ? new col(0.4f, 0.6f, 0.3f, 0.8f)
                            : index == this._hoveredIndex ? new col(0.35f, 0.5f, 0.8f, 0.8f)
                            : new col(0.15f, 0.2f, 0.3f, 0.6f);

                        spb.Draw(Textures.PixUnit, rowRect, null, bgColor,
                            0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.06f);

                        // Draw recipe: [Material Icons] -> [Result Icons]
                        float iconSize = rowHeight * 0.7f;
                        float iconY = rowRect.Y + (rowHeight - iconSize) * 0.5f;
                        float currentX = rowRect.X + 5;

                        // Materials
                        foreach (var material in recipe.Materials)
                        {
                            if (this._idTable != null)
                            {
                                var itemId = this._idTable.GetIdForItem(material.ItemNamespaceIdentifier);
                                var item = this._idTable.GetItem(itemId);
                                if (item?.ItemConfig.Icon != null)
                                {
                                    rect iconRect = new rect(currentX, iconY, iconSize, iconSize);
                                    spb.Draw(item.ItemConfig.Icon, iconRect, null, col.White,
                                        0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.07f);

                                    // Count badge
                                    if (material.Count > 1)
                                    {
                                        string countText = material.Count.ToString();
                                        spb.DrawString(Fonts.Unifont, countText,
                                            new vec2(iconRect.Right - 12, iconRect.Bottom - 14),
                                            col.White, 0f, vec2.Zero, 0.5f * this.ScaleFactor, SpriteEffects.None, 0.08f);
                                    }
                                }
                            }
                            currentX += iconSize + 2;
                        }

                        // Arrow
                        string arrow = MenuLocalization.UISynthesisArrow ?? "→";
                        vec2 arrowSize = Fonts.Unifont.MeasureString(arrow) * 0.8f * this.ScaleFactor;
                        float arrowX = rowRect.X + rowRect.Width * 0.5f - arrowSize.X * 0.5f;
                        spb.DrawString(Fonts.Unifont, arrow, new vec2(arrowX, iconY + iconSize * 0.2f),
                            col.White, 0f, vec2.Zero, 0.8f * this.ScaleFactor, SpriteEffects.None, 0.07f);

                        // Results
                        currentX = rowRect.X + rowRect.Width * 0.6f;
                        foreach (var result in recipe.Results)
                        {
                            if (this._idTable != null)
                            {
                                var itemId = this._idTable.GetIdForItem(result.ItemNamespaceIdentifier);
                                var item = this._idTable.GetItem(itemId);
                                if (item?.ItemConfig.Icon != null)
                                {
                                    rect iconRect = new rect(currentX, iconY, iconSize, iconSize);
                                    spb.Draw(item.ItemConfig.Icon, iconRect, null, col.White,
                                        0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.07f);

                                    // Count badge
                                    if (result.Count > 1)
                                    {
                                        string countText = result.Count.ToString();
                                        spb.DrawString(Fonts.Unifont, countText,
                                            new vec2(iconRect.Right - 12, iconRect.Bottom - 14),
                                            col.White, 0f, vec2.Zero, 0.5f * this.ScaleFactor, SpriteEffects.None, 0.08f);
                                    }
                                }
                            }
                            currentX += iconSize + 2;
                        }

                        // Row separator
                        DrawingUtil.DrawLine(
                            new vec2(rowRect.X, rowRect.Bottom),
                            new vec2(rowRect.Right, rowRect.Bottom),
                            1f, new col(0.3f, 0.4f, 0.5f), 0.08f, Textures.PixUnit);
                    }
                }
            }

            #endregion
        }
    }
}
