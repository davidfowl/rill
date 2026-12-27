# Relative timer refresh cost

Ten pairs per mode, alternating order on one logical CPU. Each trial performs 4,194,304 ScheduleAfter calls including timestamp reads and idle deadline resets on 4,096 connection slots. Each timed loop must allocate zero managed bytes. A lower time is better.

| Mode | Before ns | Before range | After ns | After range | Median paired saving ns | Faster pairs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| JIT | 38.06 | 37.90–38.46 | 23.88 | 23.79–24.80 | 14.16 | 10/10 |
| Native AOT | 42.51 | 42.39–44.81 | 23.43 | 23.36–23.54 | 19.05 | 10/10 |
