----------------------------- MODULE DueArrival -----------------------------
EXTENDS Naturals

CONSTANT IgnoreRace, ReleaseFirst
Total == 5
Senders == 1..2
\* Time counts arrivals already due. Cursor counts accepted claims.
\* Group sizes may differ across senders because of silent sockets.
VARIABLES time, cursor, seen, size, phase, claims, released
vars == <<time, cursor, seen, size, phase, claims, released>>
Last(start, n) == IF start+n < Total THEN start+n ELSE Total
Add(a,b) == [i \in 1..Total |-> IF i \in a..b THEN claims[i]+1 ELSE claims[i]]

Init ==
    /\ time = 0 /\ cursor = 0
    /\ seen = [s \in Senders |-> 0]
    /\ size = [s \in Senders |-> 0]
    /\ phase = [s \in Senders |-> "free"]
    /\ released = {}
    /\ claims = [i \in 1..Total |-> 0]

Tick ==
    /\ time < Total
    /\ time' = time + 1
    /\ UNCHANGED <<cursor, seen, size, phase, claims, released>>

Observe(s) ==
    /\ phase[s] = "free" /\ cursor < Total
    /\ phase' = [phase EXCEPT ![s] = "race"]
    /\ seen' = [seen EXCEPT ![s] = cursor]
    /\ \E n \in 1..3 : size' = [size EXCEPT ![s] = n]
    /\ UNCHANGED <<time, cursor, claims, released>>

Try(s) ==
    LET first == seen[s] + 1
        last == Last(seen[s],size[s])
    IN  /\ phase[s] = "race"
        /\ time >= (IF ReleaseFirst THEN first ELSE last)
        /\ IF cursor = seen[s] \/ IgnoreRace
              THEN /\ cursor' = last
                   /\ claims' = Add(first,last)
                   /\ released' = released \cup first..last
                   /\ phase' = [phase EXCEPT ![s] = "free"]
              ELSE /\ phase' = [phase EXCEPT ![s] = "reserve"]
                   /\ UNCHANGED <<cursor, claims, released>>
        /\ UNCHANGED <<time, seen, size>>

\* Claim using the new cursor, which may already have advanced again.
\* Ignore any unused portion of a reservation beyond the final arrival.
Reserve(s) ==
    /\ phase[s] = "reserve"
    /\ cursor' = Last(cursor,size[s])
    /\ claims' = Add(cursor+1,cursor')
    /\ seen' = [seen EXCEPT ![s] = cursor]
    /\ phase' = [phase EXCEPT ![s] = IF cursor = Total THEN "free" ELSE "wait"]
    /\ UNCHANGED <<time, size, released>>

Release(s) ==
    LET last == Last(seen[s],size[s])
    IN  /\ phase[s] = "wait"
        /\ time >= (IF ReleaseFirst THEN seen[s]+1 ELSE last)
        /\ released' = released \cup (seen[s]+1)..last
        /\ phase' = [phase EXCEPT ![s] = "free"]
        /\ UNCHANGED <<time, cursor, claims, size, seen>>

Step == \E s \in Senders : Observe(s) \/ Try(s) \/ Reserve(s) \/ Release(s)
Done == released = 1..Total /\ \A s \in Senders : phase[s] = "free"
Next == Tick \/ Step \/ (Done /\ UNCHANGED vars)
Spec == Init /\ [][Next]_vars /\ WF_vars(Tick) /\ WF_vars(Step)

DueOnce ==
    /\ released \subseteq 1..time
    /\ released \subseteq 1..cursor
    /\ \A i \in 1..Total : claims[i] = (IF i <= cursor THEN 1 ELSE 0)
Finishes == <>Done
=============================================================================
