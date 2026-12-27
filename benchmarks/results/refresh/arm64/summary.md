# Relative timer refresh cost

Ten pairs per mode, alternating order on one logical CPU. Each trial performs 4,194,304 ScheduleAfter calls including timestamp reads and idle deadline resets on 4,096 connection slots. Each timed loop must allocate zero managed bytes. A lower time is better.

| Mode | Before ns | Before range | After ns | After range | Median paired saving ns | Faster pairs |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| JIT | 46.58 | 46.39–47.67 | 36.92 | 36.71–37.51 | 9.73 | 10/10 |
| Native AOT | 43.54 | 43.41–43.66 | 35.76 | 35.53–36.25 | 7.72 | 10/10 |
