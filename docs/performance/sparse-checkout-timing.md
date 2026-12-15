# Sparse checkout timing

**Verify all sparse patterns and report first file access separately** follows `c2d51d0f`.

The fixture copies a repository with 100,000 non-cone patterns. A local Release run took 92.37 ms against the 50 ms limit. Instrumentation put 68–80 ms of the slow samples in the first file open, before reading any pattern bytes. Twenty isolated reads took 8.1–17.4 ms. Changing how the file was read or turning off fixture precreation did not eliminate the delay.

The test now reads the copied file once to compute an independent expected string and reports that first read as `FirstFixtureReadMs`. It checks the complete normalized pattern text as well as the count and endpoints. This costs an extra fixture read and temporarily retains the source and expected strings outside the measurement. No production reader or Git process changed.

The 50 ms and 8,000,000 byte checks cover one full LovelyGit call, including opening, reading and normalizing a file the OS has already read. The serialization and payload limits are unchanged. First access on a slower disk can still take longer than 50 ms. Review the separate first-read measurement when investigating that case.

| Local run | First fixture read | LovelyGit read | Serialization |
| --- | ---: | ---: | ---: |
| Full Debug 1 | 19.37 ms | 9.67 ms | 15.20 ms |
| Full Debug 2 | 84.06 ms | 12.16 ms | 16.17 ms |

Both Debug reads allocated 6,724,352 bytes each. The Release performance suite passed all 78 tests, with an 86.7 ms fixture read and a 20.0 ms LovelyGit read. These samples describe this machine and do not predict a specific CI runner's timings.
