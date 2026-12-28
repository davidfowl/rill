--------------------------- MODULE ReceiveBatch ---------------------------
EXTENDS Naturals
CONSTANTS Replay, DropPrefix, EarlyClose

\* Three pending receives on different sockets. One home worker owns this
\* batch. During shutdown the disposer becomes the issuer after joining it.
Slots == 1..3
VARIABLES phase, cursor, head, owed, retired, closing, closed
vars == <<phase, cursor, head, owed, retired, closing, closed>>

Init ==
    /\ phase = "issue" /\ cursor = 0 /\ head = 0
    /\ owed = {} /\ retired = {} /\ closing = FALSE /\ closed = {}

\* The kernel accepts an arbitrary prefix before the issuer learns the
\* outcome. No SQPOLL thread can consume a suffix independently.
Enter(n) ==
    /\ phase = "issue" /\ n \in cursor..3
    /\ head' = n /\ owed' = owed \cup ((cursor+1)..n)
    /\ phase' = "returned"
    /\ UNCHANGED <<cursor, retired, closing, closed>>

\* A short call or EINTR retries only the suffix beyond the observed head.
Resume ==
    /\ phase = "returned"
    /\ cursor' = IF Replay THEN cursor ELSE head
    /\ phase' = IF head = 3 THEN "done" ELSE "issue"
    /\ UNCHANGED <<head, owed, retired, closing, closed>>

\* A terminal failure retires unconsumed reads locally. All previously
\* accepted operations will be drained even if their sockets are closed.
Reject ==
    /\ phase = "returned" /\ head < 3
    /\ retired' = retired \cup ((IF DropPrefix THEN cursor ELSE head)+1..3)
    /\ phase' = "done" /\ closing' = TRUE
    /\ UNCHANGED <<cursor, head, owed, closed>>

Stop ==
    /\ ~closing /\ closing' = TRUE
    /\ UNCHANGED <<phase, cursor, head, owed, retired, closed>>

Close(s) ==
    /\ closing /\ s \notin closed /\ (EarlyClose \/ phase = "done")
    /\ closed' = closed \cup {s}
    /\ UNCHANGED <<phase, cursor, head, owed, retired, closing>>

Target(s) ==
    /\ s \in owed /\ owed' = owed \ {s}
    /\ retired' = retired \cup {s}
    /\ UNCHANGED <<phase, cursor, head, closing, closed>>

Next ==
    \/ \E n \in 0..3 : Enter(n)
    \/ Resume \/ Reject \/ Stop
    \/ \E s \in Slots : Target(s) \/ Close(s)
    \/ closed = Slots /\ retired = Slots /\ UNCHANGED vars

\* A read is either still unsubmitted, kernel-owned or retired. Until
\* submission its descriptor must stay open. A retry cannot replay an SQE.
Pending == IF phase = "done" THEN {} ELSE (head+1)..3
Ownership ==
    /\ phase = "issue" => cursor = head
    /\ owed \cup retired \cup Pending = Slots
    /\ owed \cap retired = {}
    /\ Pending \cap (owed \cup retired \cup closed) = {}

\* Progress assumes a finite stream of interruptions without progress.
Progress == \E n \in (cursor+1)..3 : Enter(n)
Spec == Init /\ [][Next]_vars /\ SF_vars(Progress) /\ WF_vars(Resume)
        /\ \A s \in Slots : WF_vars(Target(s)) /\ WF_vars(Close(s))
Drains == closing ~> (retired = Slots /\ closed = Slots)
=============================================================================
