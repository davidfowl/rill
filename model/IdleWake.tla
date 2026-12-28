------------------------------ MODULE IdleWake ------------------------------
CONSTANT ClearLate
Senders == {"admission", "earlier timer", "stop"}
VARIABLES phase, work, pending, event, owner
vars == <<phase, work, pending, event, owner>>

\* One eventfd reader. No rescue by an unrelated fd or a timeout.
Init ==
    /\ phase = [i \in Senders |-> "idle"]
    /\ work = {} /\ pending = FALSE /\ event = FALSE /\ owner = "wait"

Publish(i) ==
    /\ phase[i] = "idle"
    /\ work' = work \cup {i}
    /\ phase' = [phase EXCEPT ![i] = "posted"]
    /\ UNCHANGED <<pending, event, owner>>

\* Interlocked.Exchange. Exactly the first producer owes a write.
Exchange(i) ==
    /\ phase[i] = "posted"
    /\ phase' = [phase EXCEPT ![i] = IF pending THEN "done" ELSE "owe"]
    /\ pending' = TRUE
    /\ UNCHANGED <<work, event, owner>>

Signal(i) ==
    /\ phase[i] = "owe"
    /\ phase' = [phase EXCEPT ![i] = "done"]
    /\ event' = TRUE
    /\ UNCHANGED <<work, pending, owner>>

Read ==
    /\ owner = "wait" /\ event
    /\ event' = FALSE
    /\ owner' = IF ClearLate THEN "inspect" ELSE "clear"
    /\ UNCHANGED <<phase, work, pending>>

Clear ==
    /\ owner = "clear"
    /\ pending' = FALSE
    /\ owner' = IF ClearLate THEN "wait" ELSE "inspect"
    /\ UNCHANGED <<phase, work, event>>

\* Abstract the checks before the worker may block again. Locally runnable
\* work cannot block. Once stop is observed no further progress is required.
Inspect ==
    /\ owner = "inspect"
    /\ owner' = IF "stop" \in work THEN "exit" ELSE IF ClearLate THEN "clear" ELSE "wait"
    /\ work' = {}
    /\ UNCHANGED <<phase, event, pending>>

Next == Read \/ Clear \/ Inspect
        \/ (\E i \in Senders : Publish(i) \/ Exchange(i) \/ Signal(i))
        \/ ((\A i \in Senders : phase[i] = "done") /\ UNCHANGED vars)

NoLostWake ==
    (owner = "wait" /\ work # {}) =>
        (event \/ (\E i \in Senders : phase[i] \in {"posted", "owe"}))

Spec == Init /\ [][Next]_vars
=============================================================================
