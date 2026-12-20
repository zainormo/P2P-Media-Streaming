# Measured local benchmark

One seeded peer served 20 chunks to N concurrent leechers. The dropout run used 120 chunks and two seeders; one was stopped after transfer began. HTTP baseline requests used the same file and Range-sized payloads.

| Case | Startup ms | Avg P2P chunk ms | P2P total ms | Tracker requests | Seeder bytes | HTTP requests | HTTP bytes | HTTP total ms | Dropout reroute ms |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| N=1 | 8152.105939998364 | 5.014830190702924 | 1974.1846169999917 | 41 | 10486491 | 21 | 10486491 | 102.01040900028602 | None |
| N=3 | 7660.764187001405 | 5.176698762062144 | 2635.675989000447 | 45 | 31459473 | 63 | 31459473 | 246.80829099997936 | None |
| N=5 | 7627.448158000334 | 8.626158904787319 | 4295.692584999415 | 52 | 52432455 | 105 | 52432455 | 456.5483110000059 | None |
| dropout | 7830.642188999263 | 5.760899471012132 | 4058.8773540002876 | 70 | 62914871 | — | — | — | 42 |
