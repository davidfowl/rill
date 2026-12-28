------------------------------- MODULE SplitSender -------------------------------
EXTENDS Naturals

CONSTANT EarlyRelease, LoseTail
Sessions == 4
Total == 9

\* A single writer visits all active sockets in a fixed shuffled cycle.
\* Model a send as replacing both the slot and that peer's expected state.
VARIABLES cap, group, written, published, checking, verified, ring, peer
vars == <<cap, group, written, published, checking, verified, ring, peer>>
Released == IF checking /\ EarlyRelease THEN verified + 1 ELSE verified
FullGroup == written - published = group
Tail == written = Total /\ published < written /\ ~LoseTail

Init ==
    /\ cap \in 1..Sessions /\ group \in 1..cap
    /\ written = 0 /\ published = 0 /\ verified = 0 /\ checking = FALSE
    /\ ring = [s \in 0..(cap-1) |-> Total]
    /\ peer = [s \in 0..(Sessions-1) |-> Total]

Send ==
    /\ written < Total /\ written - Released < cap /\ ~FullGroup
    /\ ring' = [ring EXCEPT ![written % cap] = written]
    /\ peer' = [peer EXCEPT ![written % Sessions] = written]
    /\ written' = written + 1
    /\ UNCHANGED <<cap, group, published, checking, verified>>

Publish ==
    /\ (FullGroup \/ Tail)
    /\ published' = written
    /\ UNCHANGED <<cap, group, written, checking, verified, ring, peer>>

Take ==
    /\ ~checking /\ verified < published
    /\ checking' = TRUE
    /\ UNCHANGED <<cap, group, written, published, verified, ring, peer>>

Verify ==
    /\ checking
    /\ verified' = verified + 1 /\ checking' = FALSE
    /\ UNCHANGED <<cap, group, written, published, ring, peer>>

Next == Send \/ Publish \/ Take \/ Verify
        \/ (verified = Total /\ UNCHANGED vars)

Spec == Init /\ [][Next]_vars /\ WF_vars(Send) /\ WF_vars(Publish)
        /\ WF_vars(Take) /\ WF_vars(Verify)

LiveSlots ==
    /\ verified <= published /\ published <= written
    /\ written - verified <= cap
    /\ \A i \in verified..(written-1) :
        /\ ring[i % cap] = i
        /\ peer[i % Sessions] = i

Drains == <>(verified = Total)
=================================================================================
