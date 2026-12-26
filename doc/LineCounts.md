# Line Count History

The following table counts LF newline bytes in tracked file blobs at the last commit of each month in the current branch's history, using committer dates. Unterminated final lines are not counted. Months without commits are omitted, and uncommitted changes are excluded.

- **Compiler Code** counts root-level `.cs` files. **Unit Test Code** counts `.cs` files under `Puma.Tests/` or the historical `test/` directory.
- **Example Code** counts source and scripts under `ExampleCode/` and the historical `Example code.txt` fixtures.
- **Documentation** counts all files under `doc/`, root-level `.md` files, and the root-level `LICENSE` and `index.html` files. PDF counts are raw newline bytes, not visible text lines.
- **Other** counts everything not classified above, including runtime source, utility scripts, configuration, and data.
- **Total Code** adds Compiler Code, Unit Test Code, Example Code, and only the source and script files in Other. Source and scripts are identified by `.cs`, `.puma`, `.cpp`, `.h`, `.hpp`, `.bat`, and `.pyw`. **Total Lines** adds all five categories, including Documentation and all of Other.

| Month   | Compiler Code | Unit Test Code | Example Code | Documentation | Other | Total Code | Total Lines |
| ------- | ------------: | -------------: | -----------: | ------------: | ----: | ---------: | ----------: |
| 2025-09 |          1103 |            496 |           58 |          8143 |   821 |       1741 |       10621 |
| 2025-10 |          1200 |            496 |           63 |          3411 |   826 |       1843 |        5996 |
| 2025-12 |          1200 |            496 |           63 |          8487 |   826 |       1843 |       11072 |
| 2026-01 |          1200 |            496 |           63 |          8390 |   826 |       1843 |       10975 |
| 2026-02 |          4261 |           1834 |           59 |          8937 |   656 |       6238 |       15747 |
| 2026-03 |          5558 |           1946 |           59 |          8944 |   669 |       7647 |       17176 |
| 2026-04 |          5621 |           2623 |           59 |          8944 |  1851 |       8924 |       19098 |
| 2026-05 |          6490 |           5284 |           59 |          9031 |  1853 |      12457 |       22717 |
| 2026-06 |          7212 |           6930 |           59 |          9050 |  2210 |      15182 |       25461 |
| 2026-07 |          8010 |           6981 |           59 |          9050 |  1317 |      15134 |       25417 |
| 2026-08 |          8067 |           6981 |           59 |          9050 |  1313 |      15191 |       25470 |
| 2026-09 |          7776 |           7926 |            0 |          9165 |  1366 |      15786 |       26233 |
| 2026-10 |          8092 |          10930 |           32 |          5337 |  1391 |      19138 |       25782 |
| 2026-11 |          8449 |          11447 |          238 |          5366 |  1424 |      20218 |       26924 |
| 2026-12 |          8935 |          11859 |          327 |         42951 |  1544 |      21205 |       65616 |
