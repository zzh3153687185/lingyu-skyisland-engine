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

            // Base scales
            private const float BASE_TITLE_SCALE = 1.0f;
            private const float BASE_BUTTON_SCALE = 0.8f;

            // UI Components
            private LightTextButton<IWorldSceneData> _materialNavUp = null!;
            private LightTextButton<IWorldSceneData> _materialNavDown = null!;
            private LightTextButton<IWorldSceneData> _productNavUp = null!;
            private LightTextButton<IWorldSceneData> _productNavDown = null!;
            private LightTextButton<IWorldSceneData> _recipeNavUp = null!;
            private LightTextButton<IWorldSceneData> _recipeNavDown = null!;
            private LightTextButton<IWorldSceneData> _craftButton = null!;
            private InputBox _materialSearchBox = null!;
            private InputBox _productSearchBox = null!;

            // Material/Product slot bars (similar to inventory)
            private SlotBar _materialSlotBar = null!;
            private SlotBar _productSlotBar = null!;
            private RecipeSlotBar _recipeMaterialSlotBar = null!;
            private RecipeSlotBar _recipeProductSlotBar = null!;

            // Data
            private List<ItemEntry> _allItems = [];
            private ItemEntry? _selectedMaterial = null;
            private ItemEntry? _selectedProduct = null;
            private IRecipeManager _recipeManager = null!;
            private List<IRecipeInfo> _filteredRecipes = [];
            private int _recipePage = 0;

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

            // Craft count display
            private int _craftableCount = 0;
            private vec2 _craftCountPosition = vec2.Zero;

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
                        // Propagate visibility to recipe slot bars and navigation
                        this._recipeMaterialSlotBar.IsVisible = value;
                        this._recipeProductSlotBar.IsVisible = value;
                        this._recipeNavUp.Visible = value;
                        this._recipeNavDown.Visible = value;
                        this._craftButton.Visible = value;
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

                // Load recipe manager and all items
                this._recipeManager = StaticTable.GetRecipeManager(RecipeType.CraftingTable.ToString());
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

                // Recipe slot bars (yellow background, show one recipe split into materials and products)
                this._recipeMaterialSlotBar = new RecipeSlotBar(this.SceneData, SLOT_COUNT)
                {
                    Surface = surf,
                    ShowRatioFormat = true, // Materials show "required/current"
                };
                this._recipeMaterialSlotBar.PageChanged += (delta) => ChangeRecipePage(delta);
                this.AddInstance(this._recipeMaterialSlotBar);

                this._recipeProductSlotBar = new RecipeSlotBar(this.SceneData, SLOT_COUNT)
                {
                    Surface = surf,
                    ShowRatioFormat = false, // Products show just the count
                };
                this._recipeProductSlotBar.PageChanged += (delta) => ChangeRecipePage(delta);
                this.AddInstance(this._recipeProductSlotBar);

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

                // Recipe navigation buttons (sides of recipe slots)
                this._recipeNavUp = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavUp)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.2f,
                    Visible = false, // Hidden until overlay opens
                };
                this._recipeNavUp.LeftClick += (_, _) => ChangeRecipePage(-1);
                this.AddInstance(this._recipeNavUp);

                this._recipeNavDown = new LightTextButton<IWorldSceneData>(MenuLocalization.UISettingsNavDown)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.2f,
                    Visible = false, // Hidden until overlay opens
                };
                this._recipeNavDown.LeftClick += (_, _) => ChangeRecipePage(1);
                this.AddInstance(this._recipeNavDown);

                // Craft button between recipe material and product slots
                this._craftButton = new LightTextButton<IWorldSceneData>(MenuLocalization.UISynthesisArrow)
                {
                    Surface = surf,
                    Scale = BASE_BUTTON_SCALE * 1.5f,
                    Visible = false, // Hidden until overlay opens
                };
                this._craftButton.LeftClick += (_, _) => ApplyRecipe();
                this.AddInstance(this._craftButton);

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

            private void ChangeRecipePage(int delta)
            {
                int totalRecipes = Math.Max(1, this._filteredRecipes.Count);
                this._recipePage = (this._recipePage + delta % totalRecipes + totalRecipes) % totalRecipes;

                // Trigger scroll animation on both slot bars
                this._recipeMaterialSlotBar.StartScrollAnimation(delta);
                this._recipeProductSlotBar.StartScrollAnimation(delta);

                UpdateRecipeSlotBar();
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

                // Sort recipes by craftable count (descending order - most craftable first)
                this._filteredRecipes = recipes
                    .OrderByDescending(recipe => CalculateCraftableCount(recipe))
                    .ToList();
                this._recipePage = 0;
                UpdateRecipeSlotBar();
            }

            private void UpdateRecipeSlotBar()
            {
                int totalRecipes = this._filteredRecipes.Count;
                if (totalRecipes == 0 || this._recipePage >= totalRecipes)
                {
                    this._recipeMaterialSlotBar.SetRecipeItems([], this.SceneData.SyncInteractManager.IdTable);
                    this._recipeProductSlotBar.SetRecipeItems([], this.SceneData.SyncInteractManager.IdTable);
                    this._recipeMaterialSlotBar.SetShadowItems([], []);
                    this._recipeProductSlotBar.SetShadowItems([], []);
                    this._recipeMaterialSlotBar.SetPageInfo(0, 1);
                    this._recipeProductSlotBar.SetPageInfo(0, 1);
                    UpdateCraftableCount();
                    return;
                }

                // Show one recipe at a time
                IRecipeInfo currentRecipe = this._filteredRecipes[this._recipePage];

                // Materials on left, products on right
                this._recipeMaterialSlotBar.SetRecipeItems(currentRecipe.Materials, this.SceneData.SyncInteractManager.IdTable);
                this._recipeProductSlotBar.SetRecipeItems(currentRecipe.Results, this.SceneData.SyncInteractManager.IdTable);

                // Set shadow items for previous and next recipes
                int prevPage = (this._recipePage - 1 + totalRecipes) % totalRecipes;
                int nextPage = (this._recipePage + 1) % totalRecipes;
                IRecipeInfo prevRecipe = this._filteredRecipes[prevPage];
                IRecipeInfo nextRecipe = this._filteredRecipes[nextPage];

                this._recipeMaterialSlotBar.SetShadowItems(prevRecipe.Materials, nextRecipe.Materials);
                this._recipeProductSlotBar.SetShadowItems(prevRecipe.Results, nextRecipe.Results);

                this._recipeMaterialSlotBar.SetPageInfo(this._recipePage, totalRecipes);
                this._recipeProductSlotBar.SetPageInfo(this._recipePage, totalRecipes);

                UpdateCraftableCount();
            }

            private void ApplyRecipe()
            {
                if (this._craftableCount <= 0)
                    return;
                if (this._filteredRecipes.Count == 0 || this._recipePage >= this._filteredRecipes.Count)
                    return;

                IRecipeInfo currentRecipe = this._filteredRecipes[this._recipePage];
                var entityData = this.SceneData.PlayerController.Entity.Data;
                this.SceneData.SyncInteractManager.InitiativeInteracter.RunCraftRecipe(currentRecipe, entityData);

                this._inventoryAccessTimer = 0f;
            }

            private int CalculateCraftableCount(IRecipeInfo recipe)
            {
                int minCraftable = int.MaxValue;

                // For each material, calculate how many times we can craft based on inventory
                foreach (var material in recipe.Materials)
                {
                    long required = material.Count;
                    if (required <= 0) continue;

                    // Find the item in our items list to get current inventory count
                    ItemEntry? item = this._allItems.FirstOrDefault(i => i.NamespaceIdentifier == material.ItemNamespaceIdentifier);
                    long available = item?.Count ?? 0;

                    int craftable = (int)(available / required);
                    minCraftable = Math.Min(minCraftable, craftable);
                }

                return minCraftable == int.MaxValue ? 0 : minCraftable;
            }

            private void UpdateCraftableCount()
            {
                if (this._filteredRecipes.Count == 0 || this._recipePage >= this._filteredRecipes.Count)
                {
                    this._craftableCount = 0;
                    return;
                }

                IRecipeInfo currentRecipe = this._filteredRecipes[this._recipePage];
                this._craftableCount = CalculateCraftableCount(currentRecipe);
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
                // Update linked selection in recipe material slot bar
                this._recipeMaterialSlotBar.SetLinkedSelection(this._selectedMaterial?.NamespaceIdentifier);
                this._recipeProductSlotBar.SetLinkedSelection(null);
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
                // Update linked selection in recipe product slot bar
                this._recipeProductSlotBar.SetLinkedSelection(this._selectedProduct?.NamespaceIdentifier);
                this._recipeMaterialSlotBar.SetLinkedSelection(null);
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

                    // Build dictionary by namespace identifier for recipe slot bars
                    Dictionary<string, long> countsByNamespace = [];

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
                        countsByNamespace[item.NamespaceIdentifier] = item.Count;
                    }

                    // Update recipe slot bars with inventory counts
                    this._recipeMaterialSlotBar.SetInventoryCounts(countsByNamespace);
                    this._recipeProductSlotBar.SetInventoryCounts(countsByNamespace);

                    // Update craftable count based on new inventory
                    UpdateCraftableCount();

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

                // Recipe slot bars above search boxes
                // Shadow rows are behind main row, so we only need gap for main slots
                float recipeGap = 50f; // Gap above main slot area (moved up more)
                float recipeSlotBarY = searchBoxY - slotBarHeight - recipeGap;

                // Recipe materials on left (aligned with material slot bar, same size)
                this._recipeMaterialSlotBar.Area = new rect(inventoryLeft, recipeSlotBarY, slotBarWidth, slotBarHeight);
                this._recipeMaterialSlotBar.SlotSize = slotSize;

                // Recipe products on right (aligned with product slot bar, same size)
                this._recipeProductSlotBar.Area = new rect(productX, recipeSlotBarY, slotBarWidth, slotBarHeight);
                this._recipeProductSlotBar.SlotSize = slotSize;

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

                // Recipe navigation (left/right of recipe slots)
                float recipeSlotBarCenterY = recipeSlotBarY + slotBarHeight * 0.5f;
                this._recipeNavUp.Scale = BASE_BUTTON_SCALE * 1.2f;
                this._recipeNavUp.Centre = new vec2(materialNavX, recipeSlotBarCenterY - navButtonSpacing);
                this._recipeNavDown.Scale = BASE_BUTTON_SCALE * 1.2f;
                this._recipeNavDown.Centre = new vec2(materialNavX, recipeSlotBarCenterY + navButtonSpacing);

                // Craft count display (right of recipe product slots, symmetric to navigation)
                this._craftCountPosition = new vec2(productNavX, recipeSlotBarCenterY);

                // Craft button centered between recipe material and product slots
                float craftButtonX = (inventoryLeft + slotBarWidth + productX) * 0.5f;
                this._craftButton.Scale = BASE_BUTTON_SCALE * 1.5f;
                this._craftButton.Centre = new vec2(craftButtonX, recipeSlotBarCenterY);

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

                // Draw craftable count (right side of recipe slots, symmetric to navigation)
                if (this._isVisible && this._filteredRecipes.Count > 0)
                {
                    string countText = $"x{this._craftableCount}";
                    float countScale = 1.0f;
                    vec2 countSize = Fonts.Unifont.MeasureString(countText) * countScale;
                    vec2 countPos = this._craftCountPosition - new vec2(countSize.X * 0.5f, countSize.Y * 0.5f);

                    // Color based on whether player can craft at least once
                    col countColor = this._craftableCount > 0 ? col.White : new col(1f, 0.4f, 0.4f);

                    // Shadow
                    spb.DrawString(Fonts.Unifont, countText, countPos + vec2.One,
                        new col(0.2f, 0.2f, 0.2f), 0f, vec2.Zero, countScale, SpriteEffects.None, 0.91f);
                    // Main text
                    spb.DrawString(Fonts.Unifont, countText, countPos,
                        countColor, 0f, vec2.Zero, countScale, SpriteEffects.None, 0.92f);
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

            /// <summary>
            /// Recipe slot bar with yellow background - shows recipe items (materials or products), no selection
            /// </summary>
            private class RecipeSlotBar : GameEntity<IWorldSceneData>
            {
                private class RecipeSlotView
                {
                    public StaticItemRegistery? Item { get; set; }
                    public Texture2D? Icon { get; set; }
                    public int RequiredCount { get; set; }
                    public long CurrentCount { get; set; }
                    public bool Hover { get; set; }
                    public bool LinkedSelected { get; set; } // Highlighted when matching item selected in slot bar below
                    public rect Area { get; set; }
                    public bool ShowRatioFormat { get; set; } = true; // True shows "required/current", false shows just count
                    private vec3 _col;
                    private float _textureAlpha = 0.0f;

                    public float ItemIconMargin { get; set; } = 4.0f;
                    public col HoverSlotBackColor { get; set; } = new(0.9f, 0.8f, 0.4f); // Brighter yellow on hover
                    public col SlotBackColor { get; set; } = new col(0.7f, 0.6f, 0.2f); // Yellow background
                    public col SlotBoundColor { get; set; } = new col(0.9f, 0.8f, 0.4f);
                    public col SlotBoundShadowColor { get; set; } = new col(0.5f, 0.45f, 0.2f);
                    public col HighlightColor { get; set; } = new col(0.4f, 0.6f, 1.0f); // Blue highlight border for linked selection
                    public float SlotBoundWidth { get; set; } = 2f;
                    public vec2 SlotBoundShadowOffset = vec2.One;
                    public float Depth { get; set; }

                    public void Update(IFrameEventArgs args)
                    {
                        col targetColor = Hover ? HoverSlotBackColor : SlotBackColor;
                        _col = vec3.Lerp(_col, targetColor.ToVector3(), args.TimeElapsed * 0.2f);
                        _textureAlpha = Lerp(_textureAlpha, Icon is null ? 0.0f : 1.0f, 0.2f * args.TimeElapsed);
                    }

                    public void Draw(IFrameEventArgs args)
                    {
                        var spb = GameStates.Global.SpriteBatch;
                        var area = this.Area;

                        // Slot background (yellow)
                        spb.Draw(
                            Textures.PixUnit, area, null,
                            new col(new col(_col), 0.875f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, this.Depth);

                        // Item icon
                        if (Icon is not null)
                        {
                            spb.Draw(
                                Icon,
                                new rect(area.TopLeft + vec2.One * ItemIconMargin, area.Size - vec2.One * 2 * ItemIconMargin),
                                null, col.White * _textureAlpha, 0.0f, vec2.Zero, vec2.One, SpriteEffects.None,
                                this.Depth + 0.005f
                            );

                            // Item count display
                            if (RequiredCount > 0)
                            {
                                FontWrapper unifont = Fonts.Unifont;
                                string numString;
                                col textColor;

                                if (ShowRatioFormat)
                                {
                                    // Materials: show "required/current" format
                                    numString = $"{RequiredCount}/{CurrentCount}";
                                    // Color based on whether player has enough items
                                    textColor = CurrentCount >= RequiredCount ? col.White : new col(1f, 0.4f, 0.4f);
                                }
                                else
                                {
                                    // Products: show just the count
                                    numString = RequiredCount.ToString();
                                    textColor = col.White;
                                }

                                float scale = 0.85f;
                                vec2 sz = unifont.MeasureString(numString) * scale;
                                spb.DrawString(
                                    unifont, numString, this.Area.BottomRight - sz - vec2.One,
                                    textColor, 0.0f, vec2.Zero, scale, SpriteEffects.None, this.Depth + 0.008f
                                );
                                spb.DrawString(
                                    unifont, numString, this.Area.BottomRight - sz + vec2.One,
                                    new col(0.3f, 0.3f, 0.3f), 0.0f, vec2.Zero, scale, SpriteEffects.None, this.Depth + 0.005f
                                );
                            }
                        }

                        // Slot border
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

                        // Highlight border for linked selection (when matching item selected below)
                        if (this.LinkedSelected)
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
                private readonly RecipeSlotView[] _slots;
                private IReadOnlyList<StaticItemRegistery> _items = [];
                private IIdTables? _idTable;
                private int _currentPage = 0;
                private int _totalPages = 1;
                private string? _linkedSelectionId = null; // Namespace identifier of linked selected item

                // Shadow items for previous/next recipes
                private IReadOnlyList<StaticItemRegistery> _prevItems = [];
                private IReadOnlyList<StaticItemRegistery> _nextItems = [];
                private Texture2D?[] _prevIcons;
                private Texture2D?[] _nextIcons;
                private int[] _prevCounts;
                private int[] _nextCounts;
                private long[] _prevCurrentCounts;
                private long[] _nextCurrentCounts;

                // Current inventory counts for recipe items
                private Dictionary<string, long> _inventoryCounts = [];

                // Scroll animation state
                private float _scrollAnimation = 0f; // 0 = no animation, 1 = complete
                private int _scrollDirection = 0; // -1 = up (prev), +1 = down (next)
                private const float SCROLL_ANIMATION_SPEED = 0.1f; // Slower animation to show effects

                // Animation data - stores old main/prev/next during animation
                private Texture2D?[] _animOldMainIcons;
                private int[] _animOldMainCounts;
                private long[] _animOldMainCurrentCounts;
                private Texture2D?[] _animOldPrevIcons;
                private int[] _animOldPrevCounts;
                private long[] _animOldPrevCurrentCounts;
                private Texture2D?[] _animOldNextIcons;
                private int[] _animOldNextCounts;
                private long[] _animOldNextCurrentCounts;

                public vec2 SlotSize { get; set; } = vec2.One * 52f;
                public rect Area { get; set; }
                public float Depth { get; set; } = 0.91f;
                public float ShadowOffset { get; set; } = 6f; // Small gap between main and shadow slots
                public float ShadowAlpha { get; set; } = 0.5f; // Transparency for shadow row panels
                public float ShadowScale { get; set; } = 0.75f; // Size scale for shadows
                public bool IsVisible { get; set; } = false; // Hidden until overlay opens
                public bool ShowRatioFormat { get; set; } = true; // True for materials (required/current), false for products (just count)

                public float MarginLeft { get; set; } = 9f;
                public float MarginRight { get; set; } = 9f;
                public float MarginTop { get; set; } = 8f; // Main row only
                public float MarginBottom { get; set; } = 7f; // Main row only
                public float BoundWidth { get; set; } = 3f;
                public vec2 BoundShadowOffset { get; set; } = vec2.One * 2f;

                public col BackColor { get; set; } = new col(0.6f, 0.55f, 0.25f); // Yellow panel background
                public col BoundColor { get; set; } = new col(0.9f, 0.8f, 0.4f);
                public col BoundShadowColor { get; set; } = new col(0.5f, 0.45f, 0.2f);
                public col OutBoundColor { get; set; } = new col(0.3f, 0.28f, 0.1f);

                public event Action<int>? PageChanged;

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

                public RecipeSlotBar(IWorldSceneData sceneData, int slotCount)
                {
                    this._sceneData = sceneData;
                    this._slotCount = slotCount;
                    this._slots = new RecipeSlotView[slotCount];
                    this._prevIcons = new Texture2D?[slotCount];
                    this._nextIcons = new Texture2D?[slotCount];
                    this._prevCounts = new int[slotCount];
                    this._nextCounts = new int[slotCount];
                    this._prevCurrentCounts = new long[slotCount];
                    this._nextCurrentCounts = new long[slotCount];
                    // Animation data arrays
                    this._animOldMainIcons = new Texture2D?[slotCount];
                    this._animOldMainCounts = new int[slotCount];
                    this._animOldMainCurrentCounts = new long[slotCount];
                    this._animOldPrevIcons = new Texture2D?[slotCount];
                    this._animOldPrevCounts = new int[slotCount];
                    this._animOldPrevCurrentCounts = new long[slotCount];
                    this._animOldNextIcons = new Texture2D?[slotCount];
                    this._animOldNextCounts = new int[slotCount];
                    this._animOldNextCurrentCounts = new long[slotCount];
                    for (int i = 0; i < slotCount; i++)
                    {
                        this._slots[i] = new RecipeSlotView();
                    }
                }

                public void SetRecipeItems(IReadOnlyList<StaticItemRegistery> items, IIdTables idTable)
                {
                    this._items = items;
                    this._idTable = idTable;
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        // Propagate display format to slot
                        this._slots[i].ShowRatioFormat = this.ShowRatioFormat;

                        if (i < items.Count)
                        {
                            StaticItemRegistery item = items[i];
                            this._slots[i].Item = item;
                            this._slots[i].RequiredCount = (int)item.Count;
                            // Get current inventory count for this item
                            this._slots[i].CurrentCount = this._inventoryCounts.TryGetValue(item.ItemNamespaceIdentifier, out long count) ? count : 0;
                            // Get item icon
                            var template = StaticTable.Find(typeof(ItemTemplate), item.ItemNamespaceIdentifier) as ItemTemplate;
                            this._slots[i].Icon = template?.ItemConfig.Icon;
                            // Update linked selection state
                            this._slots[i].LinkedSelected = this._linkedSelectionId is not null &&
                                item.ItemNamespaceIdentifier == this._linkedSelectionId;
                        }
                        else
                        {
                            this._slots[i].Item = null;
                            this._slots[i].Icon = null;
                            this._slots[i].RequiredCount = 0;
                            this._slots[i].CurrentCount = 0;
                            this._slots[i].LinkedSelected = false;
                        }
                    }
                }

                public void SetInventoryCounts(Dictionary<string, long> counts)
                {
                    this._inventoryCounts = counts;
                    // Update current counts for existing slots
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        StaticItemRegistery? item = this._slots[i].Item;
                        if (item is not null)
                        {
                            this._slots[i].CurrentCount = counts.TryGetValue(item.Value.ItemNamespaceIdentifier, out long count) ? count : 0;
                        }
                    }
                }

                public void SetPageInfo(int currentPage, int totalPages)
                {
                    this._currentPage = currentPage;
                    this._totalPages = totalPages;
                }

                public void SetLinkedSelection(string? namespaceIdentifier)
                {
                    this._linkedSelectionId = namespaceIdentifier;
                    // Update linked selection state for all slots
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        StaticItemRegistery? item = this._slots[i].Item;
                        this._slots[i].LinkedSelected = item is not null &&
                            namespaceIdentifier is not null &&
                            item.Value.ItemNamespaceIdentifier == namespaceIdentifier;
                    }
                }

                public void SetShadowItems(IReadOnlyList<StaticItemRegistery> prevItems, IReadOnlyList<StaticItemRegistery> nextItems)
                {
                    this._prevItems = prevItems;
                    this._nextItems = nextItems;

                    // Load icons, counts, and current inventory counts for shadow items
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        if (i < prevItems.Count)
                        {
                            var template = StaticTable.Find(typeof(ItemTemplate), prevItems[i].ItemNamespaceIdentifier) as ItemTemplate;
                            this._prevIcons[i] = template?.ItemConfig.Icon;
                            this._prevCounts[i] = (int)prevItems[i].Count;
                            this._prevCurrentCounts[i] = this._inventoryCounts.TryGetValue(prevItems[i].ItemNamespaceIdentifier, out long prevCount) ? prevCount : 0;
                        }
                        else
                        {
                            this._prevIcons[i] = null;
                            this._prevCounts[i] = 0;
                            this._prevCurrentCounts[i] = 0;
                        }

                        if (i < nextItems.Count)
                        {
                            var template = StaticTable.Find(typeof(ItemTemplate), nextItems[i].ItemNamespaceIdentifier) as ItemTemplate;
                            this._nextIcons[i] = template?.ItemConfig.Icon;
                            this._nextCounts[i] = (int)nextItems[i].Count;
                            this._nextCurrentCounts[i] = this._inventoryCounts.TryGetValue(nextItems[i].ItemNamespaceIdentifier, out long nextCount) ? nextCount : 0;
                        }
                        else
                        {
                            this._nextIcons[i] = null;
                            this._nextCounts[i] = 0;
                            this._nextCurrentCounts[i] = 0;
                        }
                    }
                }

                private void AlignSlots()
                {
                    vec2 mousePos = this.Surface.GetMouseXY();
                    bool mouseInArea = this.Area.Contains(mousePos);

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

                    for (int i = 0; i < this._slotCount; i++)
                    {
                        var slot = this._slots[i];
                        slot.Update(args);
                    }

                    // Progress scroll animation
                    if (this._scrollDirection != 0)
                    {
                        this._scrollAnimation += args.TimeElapsed * SCROLL_ANIMATION_SPEED;
                        if (this._scrollAnimation >= 1f)
                        {
                            this._scrollAnimation = 0f;
                            this._scrollDirection = 0;
                        }
                    }

                    // Handle scroll wheel for pagination
                    if (this.Area.Contains(mousePos))
                    {
                        int wheel = (int)MouseSystem.MouseWheelDelta;
                        if (wheel != 0 && this._scrollDirection == 0)
                        {
                            StartScrollAnimation(wheel > 0 ? -1 : 1);
                            PageChanged?.Invoke(wheel > 0 ? -1 : 1);
                        }
                    }
                }

                public void StartScrollAnimation(int direction)
                {
                    // Capture current data before it gets updated
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        this._animOldMainIcons[i] = this._slots[i].Icon;
                        this._animOldMainCounts[i] = this._slots[i].RequiredCount;
                        this._animOldMainCurrentCounts[i] = this._slots[i].CurrentCount;
                        this._animOldPrevIcons[i] = this._prevIcons[i];
                        this._animOldPrevCounts[i] = this._prevCounts[i];
                        this._animOldPrevCurrentCounts[i] = this._prevCurrentCounts[i];
                        this._animOldNextIcons[i] = this._nextIcons[i];
                        this._animOldNextCounts[i] = this._nextCounts[i];
                        this._animOldNextCurrentCounts[i] = this._nextCurrentCounts[i];
                    }
                    this._scrollDirection = direction;
                    this._scrollAnimation = 0f;
                }

                public override void Draw(IFrameEventArgs args)
                {
                    // Hide when overlay is not visible
                    if (!this.IsVisible) return;

                    var spb = GameStates.Global.SpriteBatch;

                    rect area = this.Area;
                    rect back = new(
                        area.TopLeft - new vec2(this.MarginLeft, this.MarginTop),
                        area.Size + new vec2(this.MarginLeft + this.MarginRight, this.MarginTop + this.MarginBottom)
                    );

                    // Only draw static main panel when not animating
                    if (this._scrollDirection == 0)
                    {
                        // Yellow background panel for main row
                        spb.Draw(
                            Textures.PixUnit, back, null,
                            new col(this.BackColor, 0.875f), 0.0f, vec2.Zero, vec2.One, SpriteEffects.None, this.Depth);

                        // Border and outer bound for main panel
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
                    }

                    // Draw card switching effect
                    float shadowDepth = this.Depth - 0.01f; // Behind main panel
                    float mainDepth = this.Depth + 0.02f;
                    float iconMargin = 4.0f;
                    float slotBoundWidth = 2f;

                    // Calculate animation interpolation using smooth easing
                    float t = this._scrollAnimation;
                    float easeT = t * t * (3f - 2f * t); // Smoothstep easing

                    // Slot sizes
                    vec2 shadowSlotSize = this.SlotSize * this.ShadowScale;
                    vec2 mainSlotSize = this.SlotSize;

                    // Shadow row width: slots touching with no gap
                    float shadowRowWidth = shadowSlotSize.X * this._slotCount;
                    float mainRowWidth = this.Area.Width;

                    // Center offset for shadow rows (smaller width, centered under main)
                    float shadowRowOffsetX = (mainRowWidth - shadowRowWidth) * 0.5f;

                    // Gap between rows (small overlap behind main row)
                    float overlap = shadowSlotSize.Y * 0.2f;

                    // Row Y positions: shadow rows mostly visible, small part behind main row
                    float mainY = this.Area.Y;
                    float prevY = mainY - shadowSlotSize.Y + overlap; // Above main, small part behind
                    float nextY = mainY + mainSlotSize.Y - overlap; // Below main, small part behind

                    // Draw shadow row panels (prev and next) with their own boundaries - darker and more transparent
                    float shadowPanelMargin = 4f;
                    col shadowPanelColor = new col(this.BackColor * 0.4f, this.ShadowAlpha * 0.6f);
                    col shadowBoundColor = this.BoundColor * this.ShadowAlpha * 0.5f;
                    col mainPanelColor = new col(this.BackColor, 0.875f);

                    // Panel base X position
                    float panelBaseX = this.Area.X + shadowRowOffsetX - shadowPanelMargin;
                    float shadowPanelWidth = shadowRowWidth + shadowPanelMargin * 2;
                    float shadowPanelHeight = shadowSlotSize.Y + shadowPanelMargin * 2;
                    float mainPanelWidth = this.Area.Width + this.MarginLeft + this.MarginRight;
                    float mainPanelHeight = mainSlotSize.Y + this.MarginTop + this.MarginBottom;
                    float mainPanelX = this.Area.X - this.MarginLeft;

                    if (this._scrollDirection == 0)
                    {
                        // Static panels
                        rect prevRowRect = new rect(panelBaseX, prevY - shadowPanelMargin, shadowPanelWidth, shadowPanelHeight);
                        DrawRowPanel(spb, prevRowRect, shadowPanelColor, shadowBoundColor, shadowDepth - 0.005f);

                        rect nextRowRect = new rect(panelBaseX, nextY - shadowPanelMargin, shadowPanelWidth, shadowPanelHeight);
                        DrawRowPanel(spb, nextRowRect, shadowPanelColor, shadowBoundColor, shadowDepth - 0.005f);
                    }
                    else if (this._scrollDirection == 1)
                    {
                        // Scrolling down: panels animate with cards
                        // Old prev panel: exits upward and fades out
                        float prevExitY = Lerp(prevY, prevY - shadowSlotSize.Y - overlap, easeT);
                        float prevAlpha = Lerp(1f, 0f, easeT);
                        col prevExitColor = new col(this.BackColor * 0.4f, this.ShadowAlpha * 0.6f * prevAlpha);
                        rect prevExitRect = new rect(panelBaseX, prevExitY - shadowPanelMargin, shadowPanelWidth, shadowPanelHeight);
                        DrawRowPanel(spb, prevExitRect, prevExitColor * prevAlpha, shadowBoundColor * prevAlpha, shadowDepth - 0.006f);

                        // Old main panel: shrinks and moves up to prev position
                        float mainToY = Lerp(mainY, prevY, easeT);
                        float mainToScale = Lerp(1f, this.ShadowScale, easeT);
                        float mainToPanelWidth = Lerp(mainPanelWidth, shadowPanelWidth, easeT);
                        float mainToPanelHeight = Lerp(mainPanelHeight, shadowPanelHeight, easeT);
                        float mainToPanelX = Lerp(mainPanelX, panelBaseX, easeT);
                        col mainToColor = col.Lerp(mainPanelColor, shadowPanelColor, easeT);
                        rect mainToRect = new rect(mainToPanelX, mainToY - Lerp(this.MarginTop, shadowPanelMargin, easeT), mainToPanelWidth, mainToPanelHeight);
                        DrawRowPanel(spb, mainToRect, mainToColor, col.Lerp(this.BoundColor, shadowBoundColor, easeT), shadowDepth - 0.004f);

                        // Old next panel: grows and moves up to main position
                        float nextToY = Lerp(nextY, mainY, easeT);
                        float nextToPanelWidth = Lerp(shadowPanelWidth, mainPanelWidth, easeT);
                        float nextToPanelHeight = Lerp(shadowPanelHeight, mainPanelHeight, easeT);
                        float nextToPanelX = Lerp(panelBaseX, mainPanelX, easeT);
                        col nextToColor = col.Lerp(shadowPanelColor, mainPanelColor, easeT);
                        rect nextToRect = new rect(nextToPanelX, nextToY - Lerp(shadowPanelMargin, this.MarginTop, easeT), nextToPanelWidth, nextToPanelHeight);
                        DrawRowPanel(spb, nextToRect, nextToColor, col.Lerp(shadowBoundColor, this.BoundColor, easeT), mainDepth - 0.001f);

                        // New next panel: enters from below
                        float newNextEnterY = Lerp(nextY + shadowSlotSize.Y + overlap, nextY, easeT);
                        float newNextAlpha = Lerp(0f, 1f, easeT);
                        col newNextColor = new col(this.BackColor * 0.4f, this.ShadowAlpha * 0.6f * newNextAlpha);
                        rect newNextRect = new rect(panelBaseX, newNextEnterY - shadowPanelMargin, shadowPanelWidth, shadowPanelHeight);
                        DrawRowPanel(spb, newNextRect, newNextColor, shadowBoundColor * newNextAlpha, shadowDepth - 0.006f);
                    }
                    else // _scrollDirection == -1
                    {
                        // Scrolling up: panels animate with cards
                        // Old next panel: exits downward and fades out
                        float nextExitY = Lerp(nextY, nextY + shadowSlotSize.Y + overlap, easeT);
                        float nextAlpha = Lerp(1f, 0f, easeT);
                        col nextExitColor = new col(this.BackColor * 0.4f, this.ShadowAlpha * 0.6f * nextAlpha);
                        rect nextExitRect = new rect(panelBaseX, nextExitY - shadowPanelMargin, shadowPanelWidth, shadowPanelHeight);
                        DrawRowPanel(spb, nextExitRect, nextExitColor * nextAlpha, shadowBoundColor * nextAlpha, shadowDepth - 0.006f);

                        // Old main panel: shrinks and moves down to next position
                        float mainToY = Lerp(mainY, nextY, easeT);
                        float mainToScale = Lerp(1f, this.ShadowScale, easeT);
                        float mainToPanelWidth = Lerp(mainPanelWidth, shadowPanelWidth, easeT);
                        float mainToPanelHeight = Lerp(mainPanelHeight, shadowPanelHeight, easeT);
                        float mainToPanelX = Lerp(mainPanelX, panelBaseX, easeT);
                        col mainToColor = col.Lerp(mainPanelColor, shadowPanelColor, easeT);
                        rect mainToRect = new rect(mainToPanelX, mainToY - Lerp(this.MarginTop, shadowPanelMargin, easeT), mainToPanelWidth, mainToPanelHeight);
                        DrawRowPanel(spb, mainToRect, mainToColor, col.Lerp(this.BoundColor, shadowBoundColor, easeT), shadowDepth - 0.004f);

                        // Old prev panel: grows and moves down to main position
                        float prevToY = Lerp(prevY, mainY, easeT);
                        float prevToPanelWidth = Lerp(shadowPanelWidth, mainPanelWidth, easeT);
                        float prevToPanelHeight = Lerp(shadowPanelHeight, mainPanelHeight, easeT);
                        float prevToPanelX = Lerp(panelBaseX, mainPanelX, easeT);
                        col prevToColor = col.Lerp(shadowPanelColor, mainPanelColor, easeT);
                        rect prevToRect = new rect(prevToPanelX, prevToY - Lerp(shadowPanelMargin, this.MarginTop, easeT), prevToPanelWidth, prevToPanelHeight);
                        DrawRowPanel(spb, prevToRect, prevToColor, col.Lerp(shadowBoundColor, this.BoundColor, easeT), mainDepth - 0.001f);

                        // New prev panel: enters from above
                        float newPrevEnterY = Lerp(prevY - shadowSlotSize.Y - overlap, prevY, easeT);
                        float newPrevAlpha = Lerp(0f, 1f, easeT);
                        col newPrevColor = new col(this.BackColor * 0.4f, this.ShadowAlpha * 0.6f * newPrevAlpha);
                        rect newPrevRect = new rect(panelBaseX, newPrevEnterY - shadowPanelMargin, shadowPanelWidth, shadowPanelHeight);
                        DrawRowPanel(spb, newPrevRect, newPrevColor, shadowBoundColor * newPrevAlpha, shadowDepth - 0.006f);
                    }

                    // Draw all three rows with card switching animation
                    for (int i = 0; i < this._slotCount; i++)
                    {
                        // Slot positions: shadow rows have no gaps, main row uses original spacing
                        vec2 mainSlotOffset = (this.Area.Size - this.SlotSize) / new vec2(Math.Max(1, this._slotCount - 1), 1);
                        vec2 baseSlotPos = this.Area.TopLeft + mainSlotOffset * new vec2(i, 0);

                        // Shadow rows: slots touching (no gap)
                        float shadowSlotX = this.Area.X + shadowRowOffsetX + shadowSlotSize.X * i;

                        // Static positions for each row
                        vec2 prevPos = new vec2(shadowSlotX, prevY);
                        vec2 mainPos = new vec2(baseSlotPos.X, mainY);
                        vec2 nextPos = new vec2(shadowSlotX, nextY);

                        // Get NEW icons and counts (after data update)
                        Texture2D? newPrevIcon = i < this._prevIcons.Length ? this._prevIcons[i] : null;
                        Texture2D? newMainIcon = this._slots[i].Icon;
                        Texture2D? newNextIcon = i < this._nextIcons.Length ? this._nextIcons[i] : null;
                        int newPrevCount = i < this._prevCounts.Length ? this._prevCounts[i] : 0;
                        int newMainCount = this._slots[i].RequiredCount;
                        int newNextCount = i < this._nextCounts.Length ? this._nextCounts[i] : 0;
                        long newPrevCurrentCount = i < this._prevCurrentCounts.Length ? this._prevCurrentCounts[i] : 0;
                        long newMainCurrentCount = this._slots[i].CurrentCount;
                        long newNextCurrentCount = i < this._nextCurrentCounts.Length ? this._nextCurrentCounts[i] : 0;

                        // Get OLD icons and counts (captured before data update)
                        Texture2D? oldPrevIcon = i < this._animOldPrevIcons.Length ? this._animOldPrevIcons[i] : null;
                        Texture2D? oldMainIcon = i < this._animOldMainIcons.Length ? this._animOldMainIcons[i] : null;
                        Texture2D? oldNextIcon = i < this._animOldNextIcons.Length ? this._animOldNextIcons[i] : null;
                        int oldPrevCount = i < this._animOldPrevCounts.Length ? this._animOldPrevCounts[i] : 0;
                        int oldMainCount = i < this._animOldMainCounts.Length ? this._animOldMainCounts[i] : 0;
                        int oldNextCount = i < this._animOldNextCounts.Length ? this._animOldNextCounts[i] : 0;
                        long oldPrevCurrentCount = i < this._animOldPrevCurrentCounts.Length ? this._animOldPrevCurrentCounts[i] : 0;
                        long oldMainCurrentCount = i < this._animOldMainCurrentCounts.Length ? this._animOldMainCurrentCounts[i] : 0;
                        long oldNextCurrentCount = i < this._animOldNextCurrentCounts.Length ? this._animOldNextCurrentCounts[i] : 0;

                        if (this._scrollDirection == 0)
                        {
                            // No animation - draw static positions with NEW data
                            DrawShadowSlot(spb, prevPos, shadowSlotSize, 1f, shadowDepth,
                                newPrevIcon, newPrevCount, newPrevCurrentCount, iconMargin, slotBoundWidth);
                            DrawShadowSlot(spb, nextPos, shadowSlotSize, 1f, shadowDepth,
                                newNextIcon, newNextCount, newNextCurrentCount, iconMargin, slotBoundWidth);
                        }
                        else if (this._scrollDirection == 1)
                        {
                            // Scrolling down: oldNext→main, oldMain→prev, oldPrev exits up, newNext enters
                            // Old prev row: exits upward and fades out
                            float prevExitY = Lerp(prevY, prevY - shadowSlotSize.Y - overlap, easeT);
                            float prevAlpha = Lerp(1f, 0f, easeT);
                            DrawShadowSlot(spb, new vec2(prevPos.X, prevExitY), shadowSlotSize, prevAlpha, shadowDepth - 0.002f,
                                oldPrevIcon, oldPrevCount, oldPrevCurrentCount, iconMargin, slotBoundWidth);

                            // Old main row: shrinks and moves up to prev position
                            float mainToScale = Lerp(1f, this.ShadowScale, easeT);
                            float mainToY = Lerp(mainY, prevY, easeT);
                            float mainToX = Lerp(mainPos.X, prevPos.X, easeT);
                            float mainToAlpha = 1f;
                            vec2 mainToSize = mainSlotSize * mainToScale;
                            DrawShadowSlot(spb, new vec2(mainToX, mainToY), mainToSize, mainToAlpha, shadowDepth - 0.001f,
                                oldMainIcon, oldMainCount, oldMainCurrentCount, iconMargin, slotBoundWidth);

                            // Old next row: grows and moves up to main position
                            float nextToScale = Lerp(this.ShadowScale, 1f, easeT);
                            float nextToY = Lerp(nextY, mainY, easeT);
                            float nextToX = Lerp(nextPos.X, mainPos.X, easeT);
                            float nextToAlpha = 1f;
                            vec2 nextToSize = mainSlotSize * nextToScale;
                            DrawShadowSlot(spb, new vec2(nextToX, nextToY), nextToSize, nextToAlpha, mainDepth,
                                oldNextIcon, oldNextCount, oldNextCurrentCount, iconMargin, slotBoundWidth);

                            // New next row: enters from below
                            float newNextEnterY = Lerp(nextY + shadowSlotSize.Y + overlap, nextY, easeT);
                            float newNextAlpha = Lerp(0f, 1f, easeT);
                            DrawShadowSlot(spb, new vec2(nextPos.X, newNextEnterY), shadowSlotSize, newNextAlpha, shadowDepth - 0.002f,
                                newNextIcon, newNextCount, newNextCurrentCount, iconMargin, slotBoundWidth);
                        }
                        else // _scrollDirection == -1
                        {
                            // Scrolling up: oldPrev→main, oldMain→next, oldNext exits down, newPrev enters
                            // Old next row: exits downward and fades out
                            float nextExitY = Lerp(nextY, nextY + shadowSlotSize.Y + overlap, easeT);
                            float nextAlpha = Lerp(1f, 0f, easeT);
                            DrawShadowSlot(spb, new vec2(nextPos.X, nextExitY), shadowSlotSize, nextAlpha, shadowDepth - 0.002f,
                                oldNextIcon, oldNextCount, oldNextCurrentCount, iconMargin, slotBoundWidth);

                            // Old main row: shrinks and moves down to next position
                            float mainToScale = Lerp(1f, this.ShadowScale, easeT);
                            float mainToY = Lerp(mainY, nextY, easeT);
                            float mainToX = Lerp(mainPos.X, nextPos.X, easeT);
                            float mainToAlpha = 1f;
                            vec2 mainToSize = mainSlotSize * mainToScale;
                            DrawShadowSlot(spb, new vec2(mainToX, mainToY), mainToSize, mainToAlpha, shadowDepth - 0.001f,
                                oldMainIcon, oldMainCount, oldMainCurrentCount, iconMargin, slotBoundWidth);

                            // Old prev row: grows and moves down to main position
                            float prevToScale = Lerp(this.ShadowScale, 1f, easeT);
                            float prevToY = Lerp(prevY, mainY, easeT);
                            float prevToX = Lerp(prevPos.X, mainPos.X, easeT);
                            float prevToAlpha = 1f;
                            vec2 prevToSize = mainSlotSize * prevToScale;
                            DrawShadowSlot(spb, new vec2(prevToX, prevToY), prevToSize, prevToAlpha, mainDepth,
                                oldPrevIcon, oldPrevCount, oldPrevCurrentCount, iconMargin, slotBoundWidth);

                            // New prev row: enters from above
                            float newPrevEnterY = Lerp(prevY - shadowSlotSize.Y - overlap, prevY, easeT);
                            float newPrevAlpha = Lerp(0f, 1f, easeT);
                            DrawShadowSlot(spb, new vec2(prevPos.X, newPrevEnterY), shadowSlotSize, newPrevAlpha, shadowDepth - 0.002f,
                                newPrevIcon, newPrevCount, newPrevCurrentCount, iconMargin, slotBoundWidth);
                        }
                    }

                    // Draw main slots only when NOT animating
                    if (this._scrollDirection == 0)
                    {
                        for (int i = 0; i < this._slotCount; i++)
                        {
                            var slot = this._slots[i];
                            slot.Depth = mainDepth;
                            slot.Draw(args);
                        }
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

                private void DrawRowPanel(AuraSpriteBatch spb, rect panelRect, col backColor, col boundColor, float depth)
                {
                    // Background
                    spb.Draw(Textures.PixUnit, panelRect, null, backColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, depth);

                    // Border
                    for (int i = 0; i < 4; i++)
                    {
                        DrawingUtil.DrawLine(panelRect[i], panelRect[i + 3], 2f, boundColor, depth + 0.001f, Textures.PixUnit);
                    }
                }

                private void DrawShadowSlot(AuraSpriteBatch spb, vec2 pos, vec2 size, float alpha, float depth,
                    Texture2D? icon, int requiredCount, long currentCount, float iconMargin, float boundWidth)
                {
                    rect slotArea = new rect(pos, size);
                    col slotBackColor = new col(0.7f, 0.6f, 0.2f) * alpha;
                    col slotBoundColor = new col(0.9f, 0.8f, 0.4f) * alpha;
                    col iconColor = col.White * alpha;

                    // Slot background
                    spb.Draw(Textures.PixUnit, slotArea, null, slotBackColor, 0f, vec2.Zero, vec2.One,
                        SpriteEffects.None, depth);

                    // Slot border
                    for (int j = 0; j < 4; j++)
                    {
                        DrawingUtil.DrawLine(slotArea[j], slotArea[j + 3], boundWidth, slotBoundColor,
                            depth + 0.001f, Textures.PixUnit);
                    }

                    // Icon and count
                    if (icon is not null)
                    {
                        // Scale icon margin proportionally
                        float scaledMargin = iconMargin * (size.X / this.SlotSize.X);
                        rect iconRect = new rect(pos + vec2.One * scaledMargin, size - vec2.One * 2 * scaledMargin);
                        spb.Draw(icon, iconRect, null, iconColor, 0f, vec2.Zero, vec2.One,
                            SpriteEffects.None, depth + 0.002f);

                        // Item count display
                        if (requiredCount > 0)
                        {
                            string numString;
                            col textColor;

                            if (this.ShowRatioFormat)
                            {
                                // Materials: show "required/current" format
                                numString = $"{requiredCount}/{currentCount}";
                                // Color based on whether player has enough items
                                textColor = currentCount >= requiredCount ? col.White * alpha : new col(1f, 0.4f, 0.4f) * alpha;
                            }
                            else
                            {
                                // Products: show just the count
                                numString = requiredCount.ToString();
                                textColor = col.White * alpha;
                            }

                            float textScale = (size.X / this.SlotSize.X) * 0.85f; // Scale text with slot size
                            vec2 sz = Fonts.Unifont.MeasureString(numString) * textScale;
                            spb.DrawString(Fonts.Unifont, numString, slotArea.BottomRight - sz - vec2.One,
                                textColor, 0f, vec2.Zero, textScale, SpriteEffects.None, depth + 0.003f);
                        }
                    }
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
