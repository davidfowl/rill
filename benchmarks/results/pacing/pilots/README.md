# Pacing pilots

These screens used one run per setting, one second of warm-up, two server workers and four seconds of offered traffic. The [CPU lists and peer hashes](../manifest.txt) apply. Keep these trials separate from the [three-round study](../summary.md).

- [Third sender](third-sender.csv) used the original generator at commit 732ed8f. Three senders on CPUs 0,2,4 ran at saturation and at 300K/s. The rolling FIFO window held 24 slots per sender. The 312.9K/s C++ saturation run used 213 ms of cgroup throttling. Its subsequent paced run took 4.26 seconds for 1.2 million updates and also incurred throttling.
- [Reader](reader.csv) exercised the new counters with two senders on CPUs 0,2, 36 slots per sender and the Rill server. Each target ran with the original FIFO reader first, then eager reads. The next study alternates the low-rate order.
