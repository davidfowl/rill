---------------------------- MODULE ReadyPrefix ----------------------------
EXTENDS Naturals, Sequences, FiniteSets
CONSTANT TailFirst
VARIABLES prefix, linked, queued, count, fifo
vars == <<prefix, linked, queued, count, fifo>>

Slots == 1..3
\* Zero stands for a cookie rejected by the generation check.
Batches == UNION { [1..n -> 0..3] : n \in 1..3 }
Members(q) == { q[i] : i \in DOMAIN q }

Init ==
    /\ prefix = <<>> /\ linked = <<>> /\ queued = {}
    /\ count = 0 /\ fifo = <<>>

\* The original queue merges each notification in order.
Offer(q, id) ==
    IF id = 0 \/ id \in Members(q) THEN q ELSE Append(q, id)
RECURSIVE Merge(_, _)
Merge(q, batch) ==
    IF batch = <<>> THEN q ELSE Merge(Offer(q, Head(batch)), Tail(batch))

\* Select only the first occurrence of each live, unqueued slot.
Compact(batch) ==
    LET positions == [i \in DOMAIN batch |-> i]
        keep == SelectSeq(positions, LAMBDA i :
                    /\ batch[i] \in Slots \ queued
                    /\ \A j \in 1..(i-1) : batch[j] # batch[i])
    IN [k \in DOMAIN keep |-> batch[keep[k]]]

Poll(batch) ==
    /\ prefix = <<>>  \* Reusing the poll buffer must not drop a ready slot.
    /\ LET fresh == Compact(batch) IN
        /\ prefix' = IF count = 0 THEN fresh ELSE <<>>
        /\ linked' = IF count = 0 THEN linked ELSE linked \o fresh
        /\ queued' = queued \cup Members(fresh)
        /\ count' = count + Len(fresh)
    /\ fifo' = Merge(fifo, batch)

\* An admission, yielded turn, or timer notification between dequeues.
Post(id) ==
    /\ linked' = IF id \in queued THEN linked ELSE Append(linked, id)
    /\ count' = IF id \in queued THEN count ELSE count + 1
    /\ queued' = queued \cup {id}
    /\ UNCHANGED prefix
    /\ fifo' = Offer(fifo, id)

Take ==
    /\ count > 0
    /\ LET useLinked == prefix = <<>> \/ (TailFirst /\ linked # <<>>) IN
        /\ prefix' = IF useLinked THEN prefix ELSE Tail(prefix)
        /\ linked' = IF useLinked THEN Tail(linked) ELSE linked
        /\ queued' = queued \ {Head(IF useLinked THEN linked ELSE prefix)}
    /\ count' = count - 1
    /\ fifo' = Tail(fifo)

Next == Take \/ (\E id \in Slots : Post(id)) \/ (\E batch \in Batches : Poll(batch))
Spec == Init /\ [][Next]_vars /\ WF_vars(Take)
Equivalent ==
    /\ prefix \o linked = fifo
    /\ Members(fifo) = queued
    /\ queued \subseteq Slots
    /\ count = Len(fifo) /\ count = Cardinality(queued)
Served == \A id \in Slots : (id \in queued) ~> (id \notin queued)
=============================================================================
