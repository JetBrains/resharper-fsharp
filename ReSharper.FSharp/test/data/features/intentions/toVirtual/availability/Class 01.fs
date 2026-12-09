module Module

type A() =
    {on}member{on} {off}this{off}.{on}M{on}() ={off} 1
    member this.P{on} = 1

    static member S{off}() = 1
    member inline this.Inline{on}(x: int) = x
    member this.Inferred{on} x = x
    member this.Indexer{on} with get (i: int) = i
    member{off} this.(+) (x: int) = x

    abstract V{off}: int
    default this.V{off} = 1

    abstract {off}member{off} W{off}: int
    default this.W = 1

    abstract O{off}: int
    override this.O{off} = 1

    [<CLIEvent>]
    member this.Event{off} = Event<int>().Publish

    interface System.IDisposable with
        member this.Dispose{off}() = ()

type B() =
    inherit A()

    override this.V{off} = 2
    member this.M2{on}() = 1
