--------------------------- MODULE ConnectionOutput ---------------------------
\* Senders on any thread and one worker share a socket. See src/Rill/ConnectionOutput.cs.
\* Each action is one critical section, one system call or one wake.
EXTENDS Naturals, Sequences, FiniteSets
CONSTANTS StaleSend, StaleClose, NoCloseWait, LostTail, EarlyOwner
Senders == {1, 2}
Messages == 2
Limit == 1
Hello == <<0, 0>> \* The handshake reply.
VARIABLES pc, next, sent, owner, queued, sending, completed, closed, handshake, writing,
          wake, extra, worker, graceful, completer, open, wire, accepted
vars == <<pc, next, sent, owner, queued, sending, completed, closed, handshake, writing,
          wake, extra, worker, graceful, completer, open, wire, accepted>>

Init ==
    /\ pc = [s \in Senders |-> "ready"] /\ next = [s \in Senders |-> 1] /\ sent = 0
    /\ owner = IF EarlyOwner THEN "none" ELSE "worker"
    /\ queued = <<>> /\ sending = <<>> /\ wire = <<>> /\ accepted = {}
    /\ completed = FALSE /\ closed = FALSE /\ graceful = FALSE /\ open = TRUE
    /\ handshake = TRUE /\ writing = FALSE \* c.Write of the handshake is pending.
    /\ wake = FALSE /\ extra = 1 /\ worker = "run" /\ completer = "ready"

Pending == Len(queued) + Len(sending)
Busy == handshake \/ writing \* ConnectionContext.CanWrite is false.

\* ---- SendAsync
Send(s, more) ==
    /\ pc[s] = "ready" /\ next[s] <= Messages
    /\ IF closed \/ completed
       THEN /\ pc' = [pc EXCEPT ![s] = "told"]
            /\ UNCHANGED <<next, owner, queued, sending, accepted>>
       ELSE LET item == <<s, next[s]>> IN
            /\ next' = [next EXCEPT ![s] = @ + 1]
            /\ accepted' = accepted \cup {item}
            /\ IF owner # "none"
               THEN /\ queued' = Append(queued, item)
                    /\ pc' = [pc EXCEPT ![s] = IF Pending + 1 > Limit THEN "wait" ELSE "ready"]
                    /\ UNCHANGED <<owner, sending>>
               ELSE IF more
               THEN /\ queued' = Append(queued, item) /\ owner' = "worker"
                    /\ pc' = [pc EXCEPT ![s] = IF StaleSend THEN "look" ELSE "wake"]
                    /\ UNCHANGED sending
               ELSE /\ queued' = <<>> /\ sending' = Append(queued, item) /\ owner' = "sender"
                    /\ pc' = [pc EXCEPT ![s] = "write"]
    /\ UNCHANGED <<sent, completed, closed, handshake, writing, wake, extra, worker, graceful, completer, open, wire>>

\* The broken version reads the owner again after it left the lock.
Look(s) ==
    /\ pc[s] = "look"
    /\ pc' = [pc EXCEPT ![s] = IF owner = "sender" THEN "write" ELSE "wake"]
    /\ UNCHANGED <<next, sent, owner, queued, sending, completed, closed, handshake, writing, wake, extra, worker, graceful, completer, open, wire, accepted>>

\* The system call can take any part, or fail and take nothing.
Write(s) ==
    /\ pc[s] = "write"
    /\ \E n \in 0..Len(sending) : sent' = n /\ wire' = wire \o SubSeq(sending, 1, n)
    /\ pc' = [pc EXCEPT ![s] = "advance"]
    /\ UNCHANGED <<next, owner, queued, sending, completed, closed, handshake, writing, wake, extra, worker, graceful, completer, open, accepted>>

Advance(s) ==
    /\ pc[s] = "advance"
    /\ LET rest == SubSeq(sending, sent + 1, Len(sending))
           done == rest = <<>> /\ ~completed /\ (LostTail \/ queued = <<>>)
       IN /\ sending' = rest
          /\ owner' = IF done \/ closed THEN "none" ELSE "worker"
          /\ pc' = [pc EXCEPT ![s] = IF done \/ closed THEN "ready" ELSE "wake"]
    /\ sent' = 0
    /\ UNCHANGED <<next, queued, completed, closed, handshake, writing, wake, extra, worker, graceful, completer, open, wire, accepted>>

Wake(s) ==
    /\ pc[s] = "wake"
    /\ wake' = TRUE
    /\ pc' = [pc EXCEPT ![s] = "accepted"]
    /\ UNCHANGED <<next, sent, owner, queued, sending, completed, closed, handshake, writing, extra, worker, graceful, completer, open, wire, accepted>>

Accepted(s) ==
    /\ pc[s] = "accepted"
    /\ pc' = [pc EXCEPT ![s] = IF closed THEN "told" ELSE IF Pending > Limit THEN "wait" ELSE "ready"]
    /\ UNCHANGED <<next, sent, owner, queued, sending, completed, closed, handshake, writing, wake, extra, worker, graceful, completer, open, wire, accepted>>

\* ---- Complete
Complete ==
    /\ completer = "ready"
    /\ completed' = TRUE
    /\ IF owner = "none" /\ ~closed THEN owner' = "worker" /\ completer' = "wake"
       ELSE completer' = "done" /\ UNCHANGED owner
    /\ UNCHANGED <<pc, next, sent, queued, sending, closed, handshake, writing, wake, extra, worker, graceful, open, wire, accepted>>
WakeComplete ==
    /\ completer = "wake" /\ completer' = "done" /\ wake' = TRUE
    /\ UNCHANGED <<pc, next, sent, owner, queued, sending, completed, closed, handshake, writing, extra, worker, graceful, open, wire, accepted>>

\* ---- worker
\* The rest of Flush once CanWrite is true. held is what is left of sending.
Flush(held) ==
    IF owner # "worker" THEN UNCHANGED <<pc, owner, queued, sending, worker, graceful>> /\ writing' = FALSE
    ELSE LET take == held = <<>>
             batch == IF take THEN queued ELSE held
             left == IF take THEN 0 ELSE Len(queued)
         IN /\ sending' = batch /\ queued' = IF take THEN <<>> ELSE queued
            /\ writing' = (batch # <<>>)
            /\ owner' = IF batch = <<>> /\ ~completed THEN "none" ELSE owner
            /\ worker' = IF batch # <<>> THEN "run" ELSE IF StaleClose THEN "look" ELSE IF completed THEN "close" ELSE "run"
            /\ graceful' = (batch = <<>> /\ completed)
            \* Resume every waiting sender at half of the limit.
            /\ pc' = IF Len(batch) + left <= Limit \div 2
                     THEN [s \in Senders |-> IF pc[s] = "wait" THEN "ready" ELSE pc[s]] ELSE pc

OnWake ==
    /\ worker = "run" /\ wake /\ wake' = FALSE
    /\ IF Busy THEN UNCHANGED <<pc, owner, queued, sending, writing, worker, graceful>> ELSE Flush(sending)
    /\ UNCHANGED <<next, sent, completed, closed, handshake, extra, completer, open, wire, accepted>>

OnWritable ==
    /\ worker = "run" /\ Busy
    /\ wire' = IF handshake THEN Append(wire, Hello) ELSE wire \o sending
    /\ handshake' = FALSE
    /\ Flush(IF handshake THEN sending ELSE <<>>)
    /\ UNCHANGED <<next, sent, completed, closed, wake, extra, completer, open, accepted>>

LookClose ==
    /\ worker = "look"
    /\ worker' = IF owner = "worker" THEN "close" ELSE "run"
    /\ graceful' = (owner = "worker")
    /\ UNCHANGED <<pc, next, sent, owner, queued, sending, completed, closed, handshake, writing, wake, extra, completer, open, wire, accepted>>

\* A wake that has nothing to do with output, or the peer disconnects.
OtherWake ==
    /\ extra > 0 /\ extra' = 0 /\ wake' = TRUE
    /\ UNCHANGED <<pc, next, sent, owner, queued, sending, completed, closed, handshake, writing, worker, graceful, completer, open, wire, accepted>>
Disconnect ==
    /\ worker = "run" /\ worker' = "close" /\ graceful' = FALSE
    /\ UNCHANGED <<pc, next, sent, owner, queued, sending, completed, closed, handshake, writing, wake, extra, completer, open, wire, accepted>>

Close ==
    /\ worker = "close" /\ closed' = TRUE /\ worker' = "drain" /\ writing' = FALSE /\ handshake' = FALSE
    /\ UNCHANGED <<pc, next, sent, owner, queued, sending, completed, wake, extra, graceful, completer, open, wire, accepted>>
Release ==
    /\ worker = "drain" /\ (owner # "sender" \/ NoCloseWait)
    /\ worker' = "gone" /\ open' = FALSE
    /\ queued' = <<>> /\ sending' = <<>>
    /\ pc' = [s \in Senders |-> IF pc[s] = "wait" THEN "told" ELSE pc[s]]
    /\ UNCHANGED <<next, sent, owner, completed, closed, handshake, writing, wake, extra, graceful, completer, wire, accepted>>

Step == (\E s \in Senders : (\E more \in BOOLEAN : Send(s, more)) \/ Look(s) \/ Write(s) \/ Advance(s) \/ Wake(s) \/ Accepted(s))
        \/ Complete \/ WakeComplete \/ OnWake \/ OnWritable \/ LookClose \/ OtherWake \/ Disconnect \/ Close \/ Release
Next == Step \/ UNCHANGED vars

\* ---- what must hold
Writers == {s \in Senders : pc[s] \in {"write", "advance"}}
OneWriter == Cardinality(Writers) + (IF Busy THEN 1 ELSE 0) <= 1
SocketAlive == ~open => Writers = {}
\* Nothing lost, repeated or moved within a sender, and the handshake goes first.
Mine(s) == SelectSeq(wire, LAMBDA x : x[1] = s)
Ordered == /\ \A s \in Senders : \A i \in 1..Len(Mine(s)) : Mine(s)[i] = <<s, i>>
           /\ wire # <<>> => wire[1] = Hello
\* Output or a completion that is left always has someone who will come back for it.
NotStranded == worker = "run" =>
    /\ (queued # <<>> \/ sending # <<>> \/ completed) => owner # "none"
    /\ owner = "worker" => Busy \/ wake \/ completer = "wake" \/ \E s \in Senders : pc[s] \in {"wake", "look"}
    /\ (\E s \in Senders : pc[s] = "wait") => owner # "none"
\* Only Complete closes gracefully, and everything accepted has left by then.
CompleteClose == graceful /\ worker # "look" => completed /\ \A x \in accepted : \E i \in 1..Len(wire) : wire[i] = x

Fair == /\ \A s \in Senders : WF_vars(Look(s)) /\ WF_vars(Write(s)) /\ WF_vars(Advance(s)) /\ WF_vars(Wake(s)) /\ WF_vars(Accepted(s))
        /\ WF_vars(WakeComplete) /\ WF_vars(OnWake) /\ WF_vars(OnWritable) /\ WF_vars(LookClose) /\ WF_vars(Close) /\ WF_vars(Release)
Spec == Init /\ [][Next]_vars /\ Fair
WaitersResume == \A s \in Senders : pc[s] = "wait" ~> pc[s] # "wait"
CompletionCloses == completed ~> worker = "gone"
=============================================================================
