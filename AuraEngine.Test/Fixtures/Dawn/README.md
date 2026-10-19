# Dawn candidate test fixtures

These six CSV tables are exact copies of reviewed `dawn-0.1` candidate specifications from the coordination repository's `正式版/01_策划/02_数值与配置表/Demo_晨岛` directory, as of 2026-10-20. They validate the real configuration contract in headless CI without graphics or a private coordination-repository checkout. If candidate values change, update the runtime tables and these fixtures together and retain the design change record.

`DawnSimulationTests` finds this checked-in directory by walking from the test output folder to the repository root; no project-file content copying or machine-specific absolute path is required.
