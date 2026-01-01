# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project Overview

AuraEngine is a C# game engine built on MonoGame with a focus on voxel-based worlds. It features a sophisticated rendering pipeline, GPU-based fluid simulation, and an extensible scene/entity system.

## **CRITICAL: Localization Requirements**

**ALL user-facing text MUST use the localization system. This is non-negotiable.**

### Localization Rules
1. **NEVER hardcode user-facing strings** - Always use `MenuLocalization` class
2. **UI text, button labels, messages** - Must come from `.resx` resource files
3. **Navigation symbols** (`<`, `>`, `<<`, `>>`) - Must be localized (may differ in RTL languages)
4. **Page indicators, counters** - Use format strings from localization, not hardcoded formats like "1/3"
5. **Error messages, tooltips** - All must be in resource files

### Adding Localized Strings
1. Add entries to `AuraEngine/AssetLoading/MenuLocalization.en-US.resx`
2. Designer class auto-generates in `MenuLocalization.Designer.cs`
3. Access via `MenuLocalization.KeyName` in code
4. **Never use string literals for UI text**

### Examples
```csharp
// ❌ WRONG - Hardcoded strings
Text = "Next Page"
Text = "<<"
this._pageIndicator.Text = $"{page}/{total}";

// ✅ CORRECT - Localized
Text = MenuLocalization.UIWorldsNextPage
Text = MenuLocalization.UIWorldsFirstPage
this._pageIndicator.Text = string.Format(MenuLocalization.UIWorldsPageFormat, page, total);
```

## Build and Development Commands

### Building (from WSL)
```bash
# Build entire solution
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet build AuraEngine.sln"

# Build game client only
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet build AuraEngine.DesktopGL"
```

### Running (from WSL)
```bash
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet run --project AuraEngine.DesktopGL"
```

### Testing (from WSL)
```bash
# Run all tests
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet test AuraEngine.Test"

# Run specific test
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet test AuraEngine.Test --filter FullyQualifiedName~YourTestClass"
```

### Content Pipeline (from WSL)
```bash
# Install MonoGame tools
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet tool restore"

# Rebuild content (run after shader/asset changes)
powershell.exe -Command "cd 'C:\Users\Spade\source\repos\AuraEngine'; dotnet mgcb -@ AuraEngine/Content/Content.mgcb"
```

## Architecture Overview

### Initialization and Game Loop

**Entry Point Flow:**
1. `AuraEngine.DesktopGL/Program.cs` creates `AuraEngineGame` (MonoGame Game class)
2. `AuraEngineGame.Initialize()` calls `GameStates.Initialize()`
3. `GameStates` performs two-phase initialization:
   - Phase 1: Initialize global resources (GraphicsDevice, SpriteBatch, ContentManager)
   - Phase 2: Call all methods marked with `[GameInitializer]` attribute via reflection

**Game Loop:**
- `Update()` → `GameStates.Update()` → `CurrentScene.Update()`
- `Draw()` → `GameStates.Draw()` → `CurrentScene.Draw()` → Returns RenderTarget2D

**Key Static Class:** `GameStates` (`Framework/GameStates.cs`) - Central manager for global state, current scene, and lifecycle

### Scene System

**Architecture:**
- Scenes implement `IScene` interface
- Base class `Scene<T>` where `T : ISceneData` provides generic implementation
- Each scene has `ISceneData` containing ComponentManager, SurfaceManager, ShaderManager, EasingManager

**Scene Discovery:**
- Scenes marked with `[StartScene]` attribute are auto-discovered as the initial scene
- `GameStates.ChangeScene(IScene)` queues scene change (processed at start of next Update)

**Existing Scenes:**
- `LoadingScene` - Initial boot scene with `[StartScene]` attribute
- `UIScene` - Main menu with animated backgrounds
- `WorldScene` - Main gameplay scene for voxel world
- `CreateWorldScene`, `WorldSelectScene`, `WaterBenchmarkScene`

### Entity/Object System

**Hierarchy:**
```
IGameObject (interface)
└── GameObject<T> (abstract) - typed to specific ISceneData
    └── GameEntity<T> (abstract) - adds IDrawableObject, Surface property
        ├── ImageEntity<T>
        ├── TextEntity<T>
        └── Custom game objects
```

**Key Concepts:**
- GameObjects form parent-child trees via `AddInstance()` and `Extract()`
- `TreeUpdateOrder` controls update traversal (SelfFirst or ChildrenFirst)
- **Type Safety:** Each GameObject is typed to a specific `ISceneData` subclass
- **ComponentManager:** Extends GameObject, manages root objects in a scene, orchestrates Update/Draw cycle

**Lifecycle:** `Initialize()` → `Update()` → `Draw()` → `InstanceDestroy()`

### Rendering Pipeline

**Surface-Based Architecture:**
1. ComponentManager collects all `IDrawableObject` instances
2. Groups them by Surface (each Surface = one RenderTarget2D)
3. For each surface (sorted by priority):
   - `BeginDraw()` - sets render target, clears, begins SpriteBatch
   - All objects draw themselves
   - `EndDraw()` - ends SpriteBatch, applies post-processing effects
4. Default surface contains final composited output

**Post-Processing:**
- Surfaces support `IRenderProduction` chains (shaders, effects)
- Examples: `ShaderProduction<T>`, `ColorSplitProduction`, `GlowEffectProduction`

**Shader System:**
- `IShaderManager` creates and manages shaders
- Types: `MGShader` (MonoGame Effect-based), `GLShader` (OpenTK-based), `ComputeShader`
- Shaders stored in `AuraEngine/Content/Shaders/`
- After shader changes, rebuild with `dotnet mgcb -@ AuraEngine/Content/Content.mgcb`

### Voxel World System (Sandbox)

**Core Structure:**
- **World:** Top-level container with WorldSettings, WorldBuffer, IdTables
- **BlockChunk:** 128x128 grid of blocks (configurable via `CHUNK_SIZE_BIT = 7`)
- **CellData:** Each cell has Terrain ID and Overlay ID (2 layers)
- **BlockTemplate:** Abstract base class for all block types (marked with `[WorldTemplate]`)
- **IdTables:** Maps template types to runtime IDs, persists across world saves

**Block Rendering Pipeline:**
1. **WorldBlockDrawer:** Main rendering coordinator, calculates visible area
2. **Atlas System:** Block textures dynamically assembled into GPU texture atlas
3. **Render Group Pipeline:** Chunks split into 32x32 render groups
4. **Render Group Steps:** Each group goes through multiple `IRenderGroupStep` stages

**Render Group Steps (discovered via `[RenderGroupStep]` attribute):**
- `GroupStepTerrainVertex` - Generates terrain mesh vertices
- `GroupStepOverlayVertex` - Generates overlay mesh vertices
- `GroupStepSolidShadowCast` - Shadow casting computation
- `GroupStepFluidSimulate` - GPU-based fluid simulation (shallow water equations)
- `GroupStepFluidVertex` - Fluid rendering vertices
- `GroupStepTerrainErosion` - Terrain erosion/transition effects

**Step Management:**
- `GroupRenderStepManager` manages lifecycle (creation, pooling, LRU eviction)
- Steps can be GPU-accelerated (vertex buffers, compute shaders)

### Fluid Simulation System

**Technology:** GPU-based shallow water equations using compute shaders

**Compute Shaders (in `Content/Shaders/`):**
- `mat_water_generate.comp` - Initialize water state with Perlin noise
- `mat_water_sim.comp` - Core simulation (finite volume method, flux calculation)
- `mat_water_interact.comp` - Handle external forces (explosions, digging)

**Data Format:** Each water particle stored as Vector4:
- `.x` = water depth (height)
- `.y` = x-direction momentum (h × u_x)
- `.z` = y-direction momentum (h × u_y)
- `.a` = depth marker (> 0.5 = obstacle/non-water block)

**Enabling Fluid Simulation for a Block:**
```csharp
public class YourWaterBlock : BlockTemplate
{
    public YourWaterBlock() : base(texture, null, new() { IsFluid = true })
    {
    }
}
```

The system automatically detects blocks with `IsFluid = true` and creates GPU simulation groups.

## Code Organization

### Framework Layer (`AuraEngine/Framework/`)
- **Core:** GameStates, initialization system
- **Objects:** Scene, GameObject, GameEntity, ComponentManager
- **Render:** Surface system, shader management, sprite batching
- **Input:** KeyManager, MouseSystem, input abstraction
- **Animation:** EasingManager, easing utilities
- **Audio:** DynamicSong, audio streaming

### Sandbox Layer (`AuraEngine/Sandbox/`)
- Game-specific voxel world implementation
- Block/Item/Entity templates (marked with `[WorldTemplate]`)
- World generation (biomes, islands)
- Chunk management and serialization
- Game logic (containers, inventory, effects)

### Scenes Layer (`AuraEngine/Scenes/`)
- Concrete scene implementations
- World rendering (WorldScene, WorldBlockDrawer)
- UI scenes (UIScene, LoadingScene, menus)
- Scene-specific rendering logic (`Scenes/Worlds/` contains render steps)

### Utilities Layer (`AuraEngine/Utilities/`)
- Math helpers, drawing utilities
- Resource management, localization

### Profile Layer (`AuraEngine/Profile/`)
- Save/load system, file buffer management, player profiles

## Key Architectural Patterns

1. **Attribute-Based Discovery:** Use `[GameInitializer]`, `[StartScene]`, `[RenderGroupStep]`, `[WorldTemplate]` for automatic registration
2. **Generic Type Safety:** Heavy use of generics (`GameObject<T>`, `Scene<T>`) ensures compile-time type safety
3. **Component-Based:** ComponentManager orchestrates object lifecycle
4. **Surface-Based Rendering:** Multi-surface compositing with post-processing chains
5. **Data-Driven:** Templates (blocks, items, entities) separate data from logic
6. **Pooling/Eviction:** Render groups use LRU eviction for memory management
7. **Async Loading:** Scene transitions with async content loading

## Coding Conventions (from .editorconfig)

- **Indentation:** 4 spaces, CRLF line endings
- **Namespaces:** File-scoped namespaces
- **Typing:** Explicit types, avoid `var`
- **Naming:**
  - Private/internal fields: `_camelCase`
  - Interfaces: `IPascalCase`
  - Types: `PascalCase`
  - Public members: `PascalCase`

## Commit Conventions

Follow Conventional Commits format:
- `feat:` - New feature
- `fix:` - Bug fix
- `refactor:` - Code refactoring
- `perf:` - Performance improvement

Include before/after screenshots for rendering or scene changes.

## Important Implementation Notes

### Adding New Block Types
1. Create class extending `BlockTemplate` in `Sandbox/Blocks/`
2. Mark with `[WorldTemplate]` attribute (implicit via base class)
3. Set `BlockConfig` properties (IsTerrain, IsFluid, BreakLevel, Hardness)
4. Register texture in `AssetLoading/Textures.cs`

### Adding New Render Group Steps
1. Create class implementing `IRenderGroupStep` in `Scenes/Worlds/`
2. Mark with `[RenderGroupStep]` attribute, specify Layer and Priority
3. Implement `Initialize()`, `Update()`, `Draw()` methods
4. System automatically discovers and integrates the step

### Debugging Rendering Issues
- Check `WorldBlockDrawer` for visible area calculation
- Verify render step order via Layer and Priority values
- Use `System.Diagnostics.Debug.WriteLine()` for logging (visible in debug output)
- Check if textures are in atlas via `BlockAtlasManager`

### Working with Shaders
- MonoGame shaders: `.fx` files compiled through Content Pipeline
- OpenGL compute shaders: `.comp` files, compiled at runtime
- After shader changes, run `dotnet mgcb -@ AuraEngine/Content/Content.mgcb`
- Shader parameters set via `IShader` interface (`SetValue()` methods)

## Technology Stack

- **.NET 10.0** - Modern .NET runtime
- **MonoGame 3.8.4** - Cross-platform game framework
- **OpenTK 4.9.4** - OpenGL bindings for compute shaders and advanced rendering
- **MSTest** - Unit testing framework
- **C# 12+** - Required init, pattern matching, file-scoped namespaces, collection expressions
