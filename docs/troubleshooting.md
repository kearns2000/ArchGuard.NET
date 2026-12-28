# Troubleshooting

- Build before scanning. ArchGuard reads compiled assemblies.
- If discovery finds nothing, pass `--input` with the output directory.
- If both Debug and Release outputs exist, Release is preferred unless `--configuration` is set.
- Multi-targeted copies of the same assembly are reduced to the highest available target. An assembly that exists only on another target is still selected, so a cycle cannot disappear.
- Vendor assemblies copied beside a first-party output are excluded from automatic discovery, including `Newtonsoft.Json.dll` in a folder that contains only dll files.
- Native files such as `e_sqlite3.dll` are skipped. Malformed managed binaries still return 2.
- `--baseline` pointing at a missing file is an error. Create the file first.
- Reports are written before exit code 1. If report writing fails, the command returns 2.
