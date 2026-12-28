# Hardware counters per completed send

Separate diagnostic rotation. Each server contributes three 2.5-second intervals per mode. Every interval counts user and kernel events and successful 18-byte sendto returns on the same server threads. The syscall tracepoint adds overhead. Medians are computed after normalizing each interval.

| Offer | Stack | Median sends | User cycles | Kernel cycles | Total cycles | User instructions | Kernel instructions |
|---|---|---:|---:|---:|---:|---:|---:|
| Saturated | rill | 1027756 | 1131 | 13177 | 14309 | 2081 | 22213 |
| Saturated | tokio | 855071 | 2296 | 13491 | 15789 | 2725 | 22167 |
| 315000 | rill | 792437 | 1269 | 13732 | 15001 | 2248 | 23455 |
| 315000 | tokio | 638555 | 2739 | 14268 | 17007 | 2919 | 22803 |
