// .NET 8 has no System.Threading.Lock. This stands in for it, so that the same programs build.
class Lock
{
    public void Enter() => Monitor.Enter(this);
    public object EnterScope() { Monitor.Enter(this); return this; }
    public bool TryEnter() => Monitor.TryEnter(this);
    public bool TryEnter(int milliseconds) => Monitor.TryEnter(this, milliseconds);
    public bool TryEnter(TimeSpan time) => Monitor.TryEnter(this, time);
    public void Exit() => Monitor.Exit(this);
}
