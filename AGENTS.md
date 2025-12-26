# Repository Guidelines

## Project Structure & Module Organization
- `AuraEngine/` contains the core engine code (framework utilities, sandbox systems, scenes, asset loading).
- `AuraEngine.DesktopGL/` is the DesktopGL host app with the entry point in `Program.cs`.
- `AuraEngine.Test/` contains MSTest-based unit/integration tests.
- `AuraEngine/Content/` holds MonoGame content pipeline assets, with `Content.mgcb` and shaders under `Content/Shaders/`.
- Localization resources live under `AuraEngine/AssetLoading/` as `.resx` files.

## Build, Test, and Development Commands
- `dotnet build AuraEngine.sln` builds the engine and DesktopGL host.
- `dotnet run --project AuraEngine.DesktopGL` launches the game client.
- `dotnet test AuraEngine.Test` runs the MSTest suite.
- `dotnet tool restore` installs the local MonoGame content tools.
- `dotnet mgcb -@ AuraEngine/Content/Content.mgcb` rebuilds the content pipeline (run after asset or shader changes).

## Coding Style & Naming Conventions
- C# code follows `.editorconfig`: 4 spaces, CRLF, file-scoped namespaces, and explicit types (avoid `var`).
- Private/internal fields use `_camelCase`, interfaces start with `I`, and types use PascalCase.
- Prefer IDE formatting with EditorConfig rules; do not add extra formatting tools unless discussed.

## Testing Guidelines
- Tests are in `AuraEngine.Test/` using MSTest (`[TestClass]`, `[TestMethod]`).
- Match existing naming patterns (e.g., `SlotTest`, `TypeLoading`) when adding new tests.
- Run focused tests with `dotnet test AuraEngine.Test --filter FullyQualifiedName~YourTestClass`.

## Commit & Pull Request Guidelines
- Commit messages follow Conventional Commits: `feat:`, `fix:`, `refactor:`, `perf:`.
- PRs should include a short summary, test results, and linked issues when applicable.
- Include before/after screenshots for rendering or scene changes.
