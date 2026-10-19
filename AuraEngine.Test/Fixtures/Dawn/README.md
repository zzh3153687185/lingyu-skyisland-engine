# Dawn candidate test fixtures

The simulation/checkpoint/enemy CSV tables are exact copies of reviewed `dawn-0.1` candidate specifications from the coordination repository's `正式版/01_策划/02_数值与配置表/Demo_晨岛` directory, as of 2026-10-20. `resource_nodes.csv` mirrors the runtime's versioned candidate layout in `AuraEngine/Content/Demo/Dawn/Config`. They validate the real configuration contract in headless CI without graphics or a private coordination-repository checkout. If candidate values change, update the runtime tables and these fixtures together and retain the design change record.

The checkpoint point-balance correction is documented in `Runtime/State/API.md`: expected unspent points follow XP/25 + completed rewards - learned costs, without granting the ingot milestone twice.

`DawnSimulationTests` finds this checked-in directory by walking from the test output folder to the repository root; no project-file content copying or machine-specific absolute path is required.
