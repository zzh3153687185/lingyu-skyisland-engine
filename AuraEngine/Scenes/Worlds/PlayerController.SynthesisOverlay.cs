using AuraEngine.AssetLoading;
using AuraEngine.Framework;
using AuraEngine.Framework.Input;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Sandbox;
using AuraEngine.Sandbox.Entities;
using AuraEngine.Sandbox.Slots;
using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private partial class PlayerController
    {
        /// <summary>
        /// Synthesis UI overlay that slides up from bottom of screen.
        /// Uses horizontal slot layout similar to inventory.
        /// </summary>
        internal class SynthesisOverlay : GameEntity<IWorldSceneData>
        {
            // Slot configuration - 4 items per row like a mini inventory
            private const int SLOT_COUNT = 4;
            private const float SLOT_SIZE = 64f;
            private const float SLOT_GAP = 9f;
            private const int RECIPE_VISIBLE_COUNT = 3;

            // Base scales
            private const float BASE_TITLE_SCALE = 1.0f;
            private const float BASE_BUTTON_SCALE = 0.8f;

            // UI Components
            private LightTextButton<IWorldSceneData> _craftArrow = null!;
            private LightTextButton<IWorldSceneData> _materialNavUp = null!;
            private LightTextButton<IWorldSceneData> _materialNavDown = null!;
            private LightTextButton<IWorldSceneData> _productNavUp = null!;
            private LightTextButton<IWorldSceneData> _productNavDown = null!;
            private InputBox _materialSearchBox = null!;
            private InputBox _productSearchBox = null!;

            // Material/Product slot bars (similar to inventory)
            private SlotBar _materialSlotBar = null!;
            private SlotBar _productSlotBar = null!;
            private RecipeListView _recipeList = null!;

            // Data
            private List<ItemEntry> _allItems = [];
            private ItemEntry? _selectedMaterial = null;
            private ItemEntry? _selectedProduct = null;
            private IRecipeInfo? _selectedRecipe = null;
            private IRecipeManager _recipeManager = null!;

            // Player entity for inventory access
            private readonly IWorldEntity<IPlayerEntityData> _playerEntity;
            private Task<PlayerEntityTemplate.PlayerInventory>? _inventoryTask;
            private const float INVENTORY_ACCESS_CYCLE = 10.0f; // Update every 10 frames when visible
            private float _inventoryAccessTimer = 0.0f;

            // Pagination for material/product slots
            private int _materialPage = 0;
            private int _productPage = 0;

            // Search state
            private string _lastMaterialSearch = string.Empty;
            private string _lastProductSearch = string.Empty;
            private List<ItemEntry> _filteredMaterialItems = [];
            private List<ItemEntry> _filteredProductItems = [];

            // Animation state
            private bool _isVisible = false;
            private float _slideProgress = 0f;

            // Tooltip overlay
            private TooltipOverlay _tooltipOverlay = null!;

            public SynthesisOverlay(IWorldEntity<IPlayerEntityData> playerEntity)
            {
                this._playerEntity = playerEntity;
            }

            public float SlideProgress => this._slideProgress;

            public bool IsVisible
            {
                get => this._isVisible;
                set
                {
                    if (this._isVisible != value)
                    {
                        this._isVisible = value;
                        if (value)
                        {
                            InputMethodManager.Instance.OpenInputMethod();
                            // Reload all items and trigger immediate inventory update when becoming visible
                            ReloadAllItems();
                            this._inventoryAccessTimer = 0f;
                        }
                        else
                        {
                            InputMethodManager.Instance.CloseInputMethod();
                        }
                    }
                }
            }

            public override void Initialize(ISceneData data)
            {
                base.Initialize(data);
                ISurface surf = this.SceneData.SurfaceManager.WorldUI;

                // Load recipe manager
                this._recipeManager = StaticTable.GetRecipeManager(RecipeType.CraftingTable.ToString());

                // Load all items
                LoadAllItems();

                // Search boxes above slots - fixed scale, pure white font
                this._materialSearchBox = new InputBox
                {
                    Surface = surf,
                    Text = string.Empty,
                    Scale = 0.65f,
                    Color = col.White,
                    Depth = 0.91f,
                    Bound = new rect(0, 0, 150, 30),
                };
                this.AddInstance(this._materialSearchBox);

                this._productSearchBox = new InputBox
                {
                    Surface = surf,
                    Text = string.Empty,
                    Scale = 0.65f,
                    Color = col.White,
                    Depth = 0.91f,
                    Bound = new rect(0, 0, 150, 30),
                };
                this.AddInstance(this._productSearchBox);

                // Material slot bar (4 slots, horizontal like inventory)
                this._materialSlotBar = new SlotBar(this.SceneData, SLOT_COUNT)
                {
                    Surface = surf,
                };
                this._materialSlotBar.ItemClicked += OnMaterialItemClicked;
                this._materialSlotBar.ItemHovered += OnMaterialItemHovered;
                this._materialSlotBar.PageChanged += (delta) => ChangeMaterialPage(delta);
                this.AddInstance(this._materialSlotBar);

                // Product slot bar (4 slots, horizontal like inventory)
                this._productSlotBar = new SlotBar(this.SceneData, SLOT_COUNT)
                {
                    Surface = surf,
                };
                this._productSlotBar.ItemClicked += OnProductItemClicked;
                this._productSlotBar.ItemHovered += OnProductItemHovered;
                this._productSlotBar.PageChanged += (delta) => ChangeProductPage(delta);
                this.AddInstance(this._productSlotBar);

                // Recipe list (center)
                this._recipeList = new RecipeListView(this.SceneData, RECIPE_VISIBLE_COUNT)
                {
                    Surface = surf,
                };
                this._recipeList.RecipeSelected += OnRecipeSelected;
                this.AddInstance(this._recipeList);

                // Arrow between materials and products - also serves as craft button
                this._craftArrow = new LightTextButton<IWorldSceneData>(MenuLocalization.UISynthesisArrow)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.5f,
                };
                this._craftArrow.LeftClick += (_, _) => ExecuteCraft();
                this.AddInstance(this._craftArrow);

                // Material navigation buttons (left of material slots)
                this._materialNavUp = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavUp)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.2f,
                };
                this._materialNavUp.LeftClick += (_, _) => ChangeMaterialPage(-1);
                this.AddInstance(this._materialNavUp);

                this._materialNavDown = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavDown)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.2f,
                };
                this._materialNavDown.LeftClick += (_, _) => ChangeMaterialPage(1);
                this.AddInstance(this._materialNavDown);

                // Product navigation buttons (right of product slots)
                this._productNavUp = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavUp)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.2f,
                };
                this._productNavUp.LeftClick += (_, _) => ChangeProductPage(-1);
                this.AddInstance(this._productNavUp);

                this._productNavDown = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavDown)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.2f,
                };
                this._productNavDown.LeftClick += (_, _) => ChangeProductPage(1);
                this.AddInstance(this._productNavDown);

                // Tooltip overlay (added last so it draws on top)
                this._tooltipOverlay = new TooltipOverlay
                {
                    Surface = surf,
                };
                this.AddInstance(this._tooltipOverlay);

                // Initialize slot bars with items
                this._filteredMaterialItems = [.. this._allItems];
                this._filteredProductItems = [.. this._allItems];
                UpdateSlotBars();
                RefreshRecipes();
            }

            private void LoadAllItems()
            {
                this._allItems.Clear();
                var idTable = this.SceneData.SyncInteractManager.IdTable;

                // Get ALL item templates from StaticTable, not just registered ones
                foreach (ItemTemplate item in StaticTable.GetAllTemplates<ItemTemplate>())
                {
                    // Try to get item ID - returns MaxValue if not registered
                    // Items not registered can't be in inventory, so count will be 0
                    ushort id = idTable.TryGetIdForItem(item.NamespaceIdentifier);
                    this._allItems.Add(new ItemEntry
                    {
                        ItemId = id,
                        Template = item,
                        NamespaceIdentifier = item.NamespaceIdentifier,
                    });
                }
            }

            private void ReloadAllItems()
            {
                // Preserve selection by NamespaceIdentifier
                string? selectedMaterialId = this._selectedMaterial?.NamespaceIdentifier;
                string? selectedProductId = this._selectedProduct?.NamespaceIdentifier;

                // Reload items from game
                LoadAllItems();

                // Reset pagination
                this._materialPage = 0;
                this._productPage = 0;

                // Refresh filtered lists with current search text
                FilterMaterialItems(this._lastMaterialSearch);
                FilterProductItems(this._lastProductSearch);

                // Restore selections
                this._selectedMaterial = selectedMaterialId != null
                    ? this._allItems.FirstOrDefault(i => i.NamespaceIdentifier == selectedMaterialId)
                    : null;
                this._selectedProduct = selectedProductId != null
                    ? this._allItems.FirstOrDefault(i => i.NamespaceIdentifier == selectedProductId)
                    : null;

                UpdateSlotBars();
            }

            private void UpdateSlotBars()
            {
                // Update material slots with current page from filtered items
                var materialItems = this._filteredMaterialItems
                    .Skip(this._materialPage * SLOT_COUNT)
                    .Take(SLOT_COUNT)
                    .ToList();
                this._materialSlotBar.SetItems(materialItems, this._selectedMaterial);
                this._materialSlotBar.SetPageInfo(this._materialPage, (this._filteredMaterialItems.Count + SLOT_COUNT - 1) / SLOT_COUNT);

                // Update product slots with current page from filtered items
                var productItems = this._filteredProductItems
                    .Skip(this._productPage * SLOT_COUNT)
                    .Take(SLOT_COUNT)
                    .ToList();
                this._productSlotBar.SetItems(productItems, this._selectedProduct);
                this._productSlotBar.SetPageInfo(this._productPage, (this._filteredProductItems.Count + SLOT_COUNT - 1) / SLOT_COUNT);
            }

            private void ChangeMaterialPage(int delta)
            {
                int totalPages = Math.Max(1, (this._filteredMaterialItems.Count + SLOT_COUNT - 1) / SLOT_COUNT);
                this._materialPage = (this._materialPage + delta % totalPages + totalPages) % totalPages;
                UpdateSlotBars();
            }

            private void ChangeProductPage(int delta)
            {
                int totalPages = Math.Max(1, (this._filteredProductItems.Count + SLOT_COUNT - 1) / SLOT_COUNT);
                this._productPage = (this._productPage + delta % totalPages + totalPages) % totalPages;
                UpdateSlotBars();
            }

            private void FilterMaterialItems(string searchText)
            {
                this._materialPage = 0;
                if (string.IsNullOrWhiteSpace(searchText))
                {
                    this._filteredMaterialItems = this._allItems
                        .OrderByDescending(i => i.Count)
                        .ToList();
                }
                else
                {
                    this._filteredMaterialItems = this._allItems
                        .Where(i => i.NamespaceIdentifier.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(i => i.Count)
                        .ToList();
                }
                UpdateSlotBars();
            }

            private void FilterProductItems(string searchText)
            {
                this._productPage = 0;
                if (string.IsNullOrWhiteSpace(searchText))
                {
                    this._filteredProductItems = this._allItems
                        .OrderByDescending(i => i.Count)
                        .ToList();
                }
                else
                {
                    this._filteredProductItems = this._allItems
                        .Where(i => i.NamespaceIdentifier.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(i => i.Count)
                        .ToList();
                }
                UpdateSlotBars();
            }

            private void OnMaterialItemClicked(ItemEntry item)
            {
                // Clear product selection when selecting material
                this._selectedProduct = null;

                if (this._selectedMaterial == item)
                {
                    this._selectedMaterial = null;
                }
                else
                {
                    this._selectedMaterial = item;
                }
                UpdateSlotBars();
                RefreshRecipes();
            }

            private void OnProductItemClicked(ItemEntry item)
            {
                // Clear material selection when selecting product
                this._selectedMaterial = null;

                if (this._selectedProduct == item)
                {
                    this._selectedProduct = null;
                }
                else
                {
                    this._selectedProduct = item;
                }
                UpdateSlotBars();
                RefreshRecipes();
            }

            private void OnItemHovered(ItemEntry? item)
            {
                this._tooltipOverlay.SetTooltip(item?.Template?.NamespaceIdentifier);
            }

            // Track hover state for each slot bar separately
            private ItemEntry? _materialHoveredItem = null;
            private ItemEntry? _productHoveredItem = null;

            private void OnMaterialItemHovered(ItemEntry? item)
            {
                this._materialHoveredItem = item;
                UpdateTooltip();
            }

            private void OnProductItemHovered(ItemEntry? item)
            {
                this._productHoveredItem = item;
                UpdateTooltip();
            }

            private void UpdateTooltip()
            {
                // Show tooltip for whichever slot bar has a hovered item
                var hoveredItem = this._materialHoveredItem ?? this._productHoveredItem;
                this._tooltipOverlay.SetTooltip(hoveredItem?.Template?.NamespaceIdentifier);
            }

            private void OnRecipeSelected(IRecipeInfo? recipe)
            {
                this._selectedRecipe = recipe;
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

                this._recipeList.SetRecipes(recipes.ToList(), this.SceneData.SyncInteractManager.IdTable);
                this._selectedRecipe = null;
            }

            private bool CanCraftRecipe(IRecipeInfo recipe)
            {
                return true; // TODO: Implement actual inventory check
            }

            private void ExecuteCraft()
            {
                if (this._selectedRecipe == null) return;
                if (!CanCraftRecipe(this._selectedRecipe)) return;
                // TODO: Implement actual crafting logic
                RefreshRecipes();
            }

            private void UpdateInventoryCounts(IFrameEventArgs args)
            {
                // Only update when visible
                if (!this._isVisible) return;

                // Request inventory access periodically
                if (this._inventoryTask is null)
                {
                    this._inventoryAccessTimer -= args.TimeElapsed;
                    if (this._inventoryAccessTimer <= 0)
                    {
                        this._inventoryAccessTimer = INVENTORY_ACCESS_CYCLE;
                        var cbuf = this.SceneData.SyncInteractManager.ContainerBuffer;
                        this._inventoryTask = cbuf.AccessAsync<PlayerEntityTemplate.PlayerInventory>(this._playerEntity.Data.InventoryId);
                    }
                }

                // Process inventory when ready
                if (this._inventoryTask is not null && this._inventoryTask.IsCompleted)
                {
                    var inventory = this._inventoryTask.Result;
                    var idTable = this.SceneData.SyncInteractManager.IdTable;

                    // Count items in inventory
                    Dictionary<ushort, long> itemCounts = [];
                    foreach (var slot in inventory.Slots)
                    {
                        if (slot.Stored.ItemId != 0 && slot.Stored.Count > 0)
                        {
                            if (itemCounts.TryGetValue(slot.Stored.ItemId, out long existing))
                            {
                                itemCounts[slot.Stored.ItemId] = existing + slot.Stored.Count;
                            }
                            else
                            {
                                itemCounts[slot.Stored.ItemId] = slot.Stored.Count;
                            }
                        }
                    }

                    // Update all items with counts (including zero for items not in inventory)
                    // Also refresh item IDs for newly registered items
                    foreach (var item in this._allItems)
                    {
                        // Refresh ID if it was previously unregistered
                        if (item.ItemId == ushort.MaxValue)
                        {
                            item.ItemId = idTable.TryGetIdForItem(item.NamespaceIdentifier);
                        }
                        item.Count = itemCounts.TryGetValue(item.ItemId, out long count) ? count : 0;
                    }

                    // Re-sort and update filtered lists
                    SortAndUpdateFilteredItems();
                    UpdateSlotBars();

                    this._inventoryTask = null;
                }
            }

            private void SortAndUpdateFilteredItems()
            {
                // Sort by count descending (items with more count first)
                this._filteredMaterialItems = this._filteredMaterialItems
                    .OrderByDescending(i => i.Count)
                    .ToList();
                this._filteredProductItems = this._filteredProductItems
                    .OrderByDescending(i => i.Count)
                    .ToList();
            }

            public override void Update(IFrameEventArgs args)
            {
                // Handle slide animation
                float targetProgress = this._isVisible ? 1f : 0f;
                this._slideProgress = Lerp(this._slideProgress, targetProgress, args.TimeElapsed * 0.12f);

                // Update inventory counts periodically
                UpdateInventoryCounts(args);

                // Update layout
                ISurface surf = this.SceneData.SurfaceManager.WorldUI;
                vec2 resolution = surf.XY(1f, 1f);
                UpdateLayout(resolution);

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
                if (this._isVisible && GameStates.KeyInput.OnPress(Keys.Escape))
                {
                    this.IsVisible = false;
                }
            }

            private void UpdateLayout(vec2 resolution)
            {
                float scaleFactor = MathF.Min(resolution.X / 800f, resolution.Y / 480f);

                // Fixed dimensions - no scaling like inventory
                vec2 slotSize = vec2.One * SLOT_SIZE;
                float inventorySlotCount = 9;
                float inventoryWidth = slotSize.X * inventorySlotCount + SLOT_GAP * (inventorySlotCount - 1);
                float slotBarWidth = slotSize.X * SLOT_COUNT + SLOT_GAP * (SLOT_COUNT - 1);
                float slotBarHeight = slotSize.Y;

                // Calculate inventory-aligned X positions
                float inventoryLeft = (resolution.X - inventoryWidth) * 0.5f;
                float inventoryRight = inventoryLeft + inventoryWidth;

                // Position at bottom of screen like inventory, slide up when visible
                float baseY = resolution.Y - 15f - slotBarHeight;
                float slideOffset = (slotBarHeight + 150f) * (1f - this._slideProgress);
                float slotRowY = baseY + slideOffset;

                // Material slots aligned with left edge of inventory
                this._materialSlotBar.Area = new rect(inventoryLeft, slotRowY, slotBarWidth, slotBarHeight);
                this._materialSlotBar.SlotSize = slotSize;

                // Product slots aligned with right edge of inventory
                float productX = inventoryRight - slotBarWidth;
                this._productSlotBar.Area = new rect(productX, slotRowY, slotBarWidth, slotBarHeight);
                this._productSlotBar.SlotSize = slotSize;

                // Search boxes - fixed height (same as CreateWorldPanel: 480 * 0.07 - 4 ≈ 30)
                // Bottom edge aligned with top edge of slot bars, with extra gap
                float searchBoxHeight = 30f;
                float searchBoxWidth = slotBarWidth;
                float slotBarTopWithMargin = slotRowY - 8f; // MarginTop of slot bar
                float searchBoxGap = 6f; // Extra gap between search box and slot bar
                float searchBoxY = slotBarTopWithMargin - searchBoxHeight - searchBoxGap;

                this._materialSearchBox.Bound = new rect(inventoryLeft, searchBoxY, searchBoxWidth, searchBoxHeight);

                this._productSearchBox.Bound = new rect(productX, searchBoxY, searchBoxWidth, searchBoxHeight);

                // Recipe list above search boxes, centered (still scaled for readability)
                float recipeWidth = 280 * scaleFactor;
                float recipeHeight = slotBarHeight * 0.8f;
                float recipeX = resolution.X * 0.5f - recipeWidth * 0.5f;
                float recipeY = searchBoxY - recipeHeight - 15f;
                this._recipeList.Bounds = new rect(recipeX, recipeY, recipeWidth, recipeHeight);
                this._recipeList.ScaleFactor = scaleFactor;

                // Craft arrow between materials and products
                this._craftArrow.Scale = BASE_BUTTON_SCALE * 1.5f;
                this._craftArrow.Centre = new vec2(resolution.X * 0.5f, slotRowY + slotBarHeight * 0.5f);

                // Navigation buttons - positioned at sides of slot bars
                float navButtonGap = 35f;
                float slotBarCenterY = slotRowY + slotBarHeight * 0.5f;
                float navButtonSpacing = 18f; // Vertical spacing between up/down

                // Material navigation (left of material slots)
                float materialNavX = inventoryLeft - navButtonGap;
                this._materialNavUp.Scale = BASE_BUTTON_SCALE * 1.2f;
                this._materialNavUp.Centre = new vec2(materialNavX, slotBarCenterY - navButtonSpacing);
                this._materialNavDown.Scale = BASE_BUTTON_SCALE * 1.2f;
                this._materialNavDown.Centre = new vec2(materialNavX, slotBarCenterY + navButtonSpacing);

                // Product navigation (right of product slots)
                float productNavX = inventoryRight + navButtonGap;
                this._productNavUp.Scale = BASE_BUTTON_SCALE * 1.2f;
                this._productNavUp.Centre = new vec2(productNavX, slotBarCenterY - navButtonSpacing);
                this._productNavDown.Scale = BASE_BUTTON_SCALE * 1.2f;
                this._productNavDown.Centre = new vec2(productNavX, slotBarCenterY + navButtonSpacing);

            }

            public override void Draw(IFrameEventArgs args)
            {
                var spb = GameStates.Global.SpriteBatch;

                // Draw input box backgrounds (like CreateWorldPanel)
                // Drawn at depth 0.025f (below InputBox content which draws at 0.05f+)
                // Material search box - darker brown
                col materialBgColor = new col(0.25f, 0.15f, 0.08f, 0.9f);
                rect materialBound = this._materialSearchBox.Bound;
                spb.Draw(Textures.PixUnit, materialBound, null, materialBgColor, 0f, vec2.Zero, vec2.One,
                    SpriteEffects.None, 0.025f);

                // Product search box - darker black
                col productBgColor = new col(0.08f, 0.08f, 0.08f, 0.9f);
                rect productBound = this._productSearchBox.Bound;
                spb.Draw(Textures.PixUnit, productBound, null, productBgColor, 0f, vec2.Zero, vec2.One,
                    SpriteEffects.None, 0.025f);

                // Draw placeholder text when input boxes are empty
                float placeholderScale = 0.65f;
                if (string.IsNullOrEmpty(this._materialSearchBox.Text))
                {
                    string materialPlaceholder = MenuLocalization.UISynthesisMaterial ?? "Material";
                    vec2 textPos = materialBound.TopLeft + new vec2(5, 5);
                    spb.DrawString(Fonts.Unifont, materialPlaceholder, textPos, col.Silver,
                        0f, vec2.Zero, placeholderScale, SpriteEffects.None, 0.03f);
                }

                if (string.IsNullOrEmpty(this._productSearchBox.Text))
                {
                    string productPlaceholder = MenuLocalization.UISynthesisProduct ?? "Product";
                    vec2 textPos = productBound.TopLeft + new vec2(5, 5);
                    spb.DrawString(Fonts.Unifont, productPlaceholder, textPos, col.Silver,
                        0f, vec2.Zero, placeholderScale, SpriteEffects.None, 0.03f);
                }
            }

            #region Inner Classes

            internal class ItemEntry
            {
                public ushort ItemId { get; set; }
                public ItemTemplate Template { get; init; } = null!;
                public string NamespaceIdentifier { get; init; } = string.Empty;
                public Texture2D? Icon => Template?.ItemConfig.Icon;
                public long Count { get; set; } = 0;
            }

            /// <summary>
            /// Horizontal slot bar - exact same layout as ContainerView/inventory, just 4 slots
            /// </summary>
            private class SlotBar : GameEntity<IWorldSceneData>
            {
                private class SlotView
                {
                    public ItemEntry? Item { get; set; }
                    public bool Hover { get; set; }
                    public bool Selected { get; set; }
                    public rect Area { get; set; }
                    private vec3 _col;
                    private float _textureAlpha = 0.0f;

                    public float ItemIconMargin { get; set; } = 4.0f;
                    public col HoverSlotBackColor { get; set; } = new(0.35f, 0.5f, 0.8f);
                    public col SlotBackColor { get; set; } = new col(0.3f, 0.45f, 0.65f);
                    public col SlotBoundColor { get; set; } = new col(0.4f, 0.6f, 1.0f);
                    public col SlotBoundShadowColor { get; set; } = new col(0.3f, 0.4f, 0.6f);
                    public col HighlightColor { get; set; } = new col(0.9f, 0.8f, 0.6f);
                    public float SlotBoundWidth { get; set; } = 2f;
                    public vec2 SlotBoundShadowOffset = vec2.One;
                    public float Depth { get; set; }

                    public void Update(IFrameEventArgs args)
                    {
                        // Only hover changes background color (like ContainerView)
                        col targetColor = Hover ? HoverSlotBackColor : SlotBackColor;
                        _col = vec3.Lerp(_col, targetColor.ToVector3(), args.TimeElapsed * 0.2f);
                        _textureAlpha = Lerp(_textureAlpha, Item?.Icon is null ? 0.0f : 1.0f, 0.2f * args.TimeElapsed);
                    }

                    public void Draw(IFrameEventArgs args)
                    {
                        var spb = GameStates.Global.SpriteBatch;
                        var area = this.Area;

                        // Slot background
                        spb.Draw(
                            Textures.PixUnit, area, null,
                            new col(new col(_col), 0.875f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, this.Depth);

                        // Item icon
                        if (Item?.Icon is not null)
                        {
                            spb.Draw(
                                Item.Icon,
                                new rect(area.TopLeft + vec2.One * ItemIconMargin, area.Size - vec2.One * 2 * ItemIconMargin),
                                null, col.White * _textureAlpha, 0.0f, vec2.Zero, vec2.One, SpriteEffects.None,
                                this.Depth + 0.005f
                            );

                            // Item count (like ContainerView) - always show, even if 0
                            FontWrapper unifont = Fonts.Unifont;
                            string numString = Item.Count.ToString();
                            float scale = 1.0f;
                            vec2 sz = unifont.MeasureString(numString) * scale;
                            spb.DrawString(
                                unifont, numString, this.Area.BottomRight - sz - vec2.One,
                                col.White, 0.0f, vec2.Zero, scale, SpriteEffects.None, this.Depth + 0.008f
                            );
                            spb.DrawString(
                                unifont, numString, this.Area.BottomRight - sz + vec2.One,
                                new col(0.3f, 0.3f, 0.3f), 0.0f, vec2.Zero, scale, SpriteEffects.None, this.Depth + 0.005f
                            );
                        }

                        // Slot border (same as ContainerView)
                        for (int i = 0; i < 4; i++)
                        {
                            DrawingUtil.DrawLine(
                                area[i], area[i + 3],
                                this.SlotBoundWidth, this.SlotBoundColor, this.Depth + 0.01f, Textures.PixUnit);
                            if (i < 2) continue;
                            DrawingUtil.DrawLine(
                                area[i] + this.SlotBoundShadowOffset, area[i + 3] + this.SlotBoundShadowOffset,
                                this.SlotBoundWidth, this.SlotBoundShadowColor, this.Depth + 0.011f, Textures.PixUnit);
                        }

                        // Highlight border for selected
                        if (this.Selected)
                        {
                            rect area2 = new(area.TopLeft - vec2.One * 2f, area.Size + vec2.One * 4f);
                            for (int i = 0; i < 4; i++)
                            {
                                DrawingUtil.DrawLine(
                                    area2[i], area2[i + 3],
                                    this.SlotBoundWidth, this.HighlightColor, this.Depth + 0.013f, Textures.PixUnit);
                            }
                        }
                    }
                }

                private readonly int _slotCount;
                private readonly SlotView[] _slots;
                private List<ItemEntry> _items = [];
                private ItemEntry? _selectedItem;
                private int _currentPage = 0;
                private int _totalPages = 1;

                // Layout matching ContainerView exactly
                public vec2 SlotSize { get; set; } = vec2.One * 64f;
                public rect Area { get; set; }
                public float Depth { get; set; } = 0.91f;

                public float MarginLeft { get; set; } = 9f;
                public float MarginRight { get; set; } = 9f;
                public float MarginTop { get; set; } = 8f;
                public float MarginBottom { get; set; } = 7f;
                public float BoundWidth { get; set; } = 3f;
                public vec2 BoundShadowOffset { get; set; } = vec2.One * 2f;

                public col BackColor { get; set; } = new col(0.3f, 0.45f, 0.7f);
                public col BoundColor { get; set; } = new col(0.4f, 0.6f, 1.0f);
                public col BoundShadowColor { get; set; } = new col(0.3f, 0.4f, 0.6f);
                public col OutBoundColor { get; set; } = new col(0.1f, 0.1f, 0.12f);

                public event Action<ItemEntry>? ItemClicked;
                public event Action<ItemEntry?>? ItemHovered;
                public event Action<int>? PageChanged;

                // Outer bound vertices (same as ContainerView)
                private readonly vec2[] _outBound = new vec2[16];
                private readonly Vp2t[] _outBoundVertices = new Vp2t[16];
                private static readonly vec2[] _offsets = [
                   -vec2.UnitY,
                    vec2.UnitX,
                    vec2.UnitY,
                   -vec2.UnitX,
                ];
                private static readonly int[] _indices = [
                    0, 1, 2, 1, 2, 3,
                    2, 3, 4, 3, 4, 5,
                    4, 5, 6, 5, 6, 7,
                    6, 7, 8, 7, 8, 9,
                    8, 9, 10, 9, 10, 11,
                    10, 11, 12, 11, 12, 13,
                    12, 13, 14, 13, 14, 15,
                    14, 15, 0, 15, 0, 1
                ];

                private readonly IWorldSceneData _sceneData;

                public SlotBar(IWorldSceneData sceneData, int slotCount)
                {
                    this._sceneData = sceneData;
                    this._slotCount = slotCount;
                    this._slots = new SlotView[slotCount];
                    for (int i = 0; i < slotCount; i++)
                    {
                        this._slots[i] = new SlotView();
                    }
                }

                public void SetItems(List<ItemEntry> items, ItemEntry? selected)
                {
                    this._items = items;
                    this._selectedItem = selected;
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        this._slots[i].Item = i < items.Count ? items[i] : null;
                        this._slots[i].Selected = this._slots[i].Item != null && this._slots[i].Item == selected;
                    }
                }

                public void SetPageInfo(int currentPage, int totalPages)
                {
                    this._currentPage = currentPage;
                    this._totalPages = totalPages;
                }

                private void AlignSlots()
                {
                    vec2 mousePos = this.Surface.GetMouseXY();
                    bool mouseInArea = this.Area.Contains(mousePos);

                    // Same offset calculation as ContainerView
                    vec2 offset = (this.Area.Size - this.SlotSize) / new vec2(Math.Max(1, this._slotCount - 1), 1);

                    for (int i = 0; i < this._slotCount; i++)
                    {
                        var slot = this._slots[i];
                        slot.Area = new rect(this.Area.TopLeft + offset * new vec2(i, 0), this.SlotSize);
                        slot.Hover = mouseInArea && slot.Area.Contains(mousePos);
                    }
                }

                public override void Update(IFrameEventArgs args)
                {
                    AlignSlots();

                    vec2 mousePos = this.Surface.GetMouseXY();
                    ItemEntry? newHovered = null;

                    // Check for hover and click
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        var slot = this._slots[i];
                        slot.Update(args);

                        if (slot.Hover && slot.Item != null)
                        {
                            newHovered = slot.Item;
                            if (MouseSystem.IsLeftClick())
                            {
                                ItemClicked?.Invoke(slot.Item);
                            }
                        }
                    }

                    // Handle scroll wheel for pagination
                    if (this.Area.Contains(mousePos))
                    {
                        int wheel = (int)MouseSystem.MouseWheelDelta;
                        if (wheel != 0)
                        {
                            PageChanged?.Invoke(wheel > 0 ? -1 : 1);
                        }
                    }

                    // Notify hover change
                    ItemHovered?.Invoke(newHovered);
                }

                public override void Draw(IFrameEventArgs args)
                {
                    var spb = GameStates.Global.SpriteBatch;

                    // Draw background panel (same as ContainerView)
                    rect area = this.Area;
                    rect back = new(
                        area.TopLeft - new vec2(this.MarginLeft, this.MarginTop),
                        area.Size + new vec2(this.MarginLeft + this.MarginRight, this.MarginTop + this.MarginBottom)
                    );

                    spb.Draw(
                        Textures.PixUnit, back, null,
                        new col(this.BackColor, 0.875f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, this.Depth);

                    // Draw border and outer bound (same as ContainerView)
                    for (int i = 0; i < 4; i++)
                    {
                        DrawingUtil.DrawLine(
                            back[i], back[i + 3],
                            this.BoundWidth, this.BoundColor, this.Depth + 0.01f, Textures.PixUnit);
                        this._outBound[i * 4] = back[i] + _offsets[i] * 2f + _offsets[(i + 1) & 3] * 2f;
                        this._outBound[i * 4 + 1] = back[i] + _offsets[i] * (BoundWidth + 2f);
                        this._outBound[i * 4 + 2] = back[i + 1] + _offsets[i] * 2f - _offsets[(i + 1) & 3] * 2f;
                        this._outBound[i * 4 + 3] = back[i + 1] + _offsets[i] * (BoundWidth + 2f);
                        float sign = i < 2 ? -1 : 1;
                        DrawingUtil.DrawLine(
                            back[i] + this.BoundShadowOffset * sign, back[i + 3] + this.BoundShadowOffset * sign,
                            this.BoundWidth, this.BoundShadowColor, this.Depth + 0.011f, Textures.PixUnit);
                    }

                    for (int i = 0; i < 16; i++)
                    {
                        this._outBoundVertices[i] = new(this._outBound[i], vec2.Zero);
                    }
                    spb.DrawVertex(Textures.PixUnit, this.Depth + 0.012f, _indices, OutBoundColor, vertices: this._outBoundVertices);

                    // Draw slots
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        var slot = this._slots[i];
                        slot.Depth = this.Depth + 0.02f;
                        slot.Draw(args);
                    }

                    // Draw page indicator if multiple pages
                    if (this._totalPages > 1)
                    {
                        string pageText = string.Format(MenuLocalization.UISynthesisPageFormat ?? "{0}/{1}",
                            this._currentPage + 1, this._totalPages);
                        vec2 textSize = Fonts.Unifont.MeasureString(pageText) * 0.5f;
                        vec2 textPos = new vec2(
                            back.X + back.Width * 0.5f - textSize.X * 0.5f,
                            back.Y + back.Height + 4f
                        );
                        spb.DrawString(Fonts.Unifont, pageText, textPos, col.Silver,
                            0f, vec2.Zero, 0.5f, SpriteEffects.None, this.Depth + 0.02f);
                    }
                }
            }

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
                    vec2 mousePos = this.Surface.GetMouseXY();
                    this._hoveredIndex = -1;

                    if (this.Bounds.Contains(mousePos))
                    {
                        int wheel = (int)MouseSystem.MouseWheelDelta;
                        if (wheel > 0 && this._scrollOffset > 0) this._scrollOffset--;
                        else if (wheel < 0 && this._scrollOffset < Math.Max(0, this._recipes.Count - this._visibleCount))
                            this._scrollOffset++;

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
                    // Just show placeholder text, no background
                    var spb = GameStates.Global.SpriteBatch;
                    string placeholderText = MenuLocalization.UISynthesisNoRecipes ?? "Recipes";
                    vec2 textSize = Fonts.Unifont.MeasureString(placeholderText) * 0.5f * this.ScaleFactor;
                    vec2 boundsCenter = new vec2(this.Bounds.X + this.Bounds.Width * 0.5f, this.Bounds.Y + this.Bounds.Height * 0.5f);
                    vec2 textPos = boundsCenter - textSize * 0.5f;
                    spb.DrawString(Fonts.Unifont, placeholderText, textPos, col.Gray,
                        0f, vec2.Zero, 0.5f * this.ScaleFactor, SpriteEffects.None, 0.92f);
                }
            }

            private class TooltipOverlay : GameEntity<IWorldSceneData>
            {
                private string? _tooltipText;

                public void SetTooltip(string? text)
                {
                    this._tooltipText = text;
                }

                public override void Update(IFrameEventArgs args)
                {
                }

                public override void Draw(IFrameEventArgs args)
                {
                    if (string.IsNullOrEmpty(this._tooltipText)) return;

                    var spb = GameStates.Global.SpriteBatch;
                    vec2 mousePos = this.Surface.GetMouseXY();

                    vec2 textSize = Fonts.Unifont.MeasureString(this._tooltipText) * 0.7f;
                    vec2 padding = new vec2(6, 3);
                    rect tooltipRect = new rect(mousePos + new vec2(10, 10), textSize + padding * 2);

                    spb.Draw(Textures.PixUnit, tooltipRect, null, new col(0.1f, 0.1f, 0.1f, 0.9f),
                        0f, vec2.Zero, vec2.One, SpriteEffects.None, 0.99f);

                    DrawingUtil.DrawLine(tooltipRect.TopLeft, tooltipRect.TopRight, 1f, col.White, 0.991f, Textures.PixUnit);
                    DrawingUtil.DrawLine(tooltipRect.TopRight, tooltipRect.BottomRight, 1f, col.White, 0.991f, Textures.PixUnit);
                    DrawingUtil.DrawLine(tooltipRect.BottomRight, tooltipRect.BottomLeft, 1f, col.White, 0.991f, Textures.PixUnit);
                    DrawingUtil.DrawLine(tooltipRect.BottomLeft, tooltipRect.TopLeft, 1f, col.White, 0.991f, Textures.PixUnit);

                    spb.DrawString(Fonts.Unifont, this._tooltipText, tooltipRect.TopLeft + padding,
                        col.White, 0f, vec2.Zero, 0.7f, SpriteEffects.None, 0.992f);
                }
            }

            #endregion
        }
    }
}
