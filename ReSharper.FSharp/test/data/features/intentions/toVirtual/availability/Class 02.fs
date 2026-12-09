module Module

type A() =
    let mutable x = 1

    member this.P1{on} with get () = x and set (value: int) = x <- value

    [<CompiledName("Foo")>]
    member this.Compiled{off}() = 1

    member this.ToString{off}() = "A"
    member this.ToString{on}(format: string) = format

type B() =
    abstract V: int
    default this.V = 1

type C() =
    inherit B()

    member this.V{off} = 2

type E() =
    inherit System.Exception()

    member this.Message{off} = "E"

type F() =
    interface System.IDisposable with
        member this.Dispose() = ()

    member this.M{on}() = 1
    member this.P{off} with get (u: unit) = 1

type G() =
    class
        member this.M1{on}() = 1
    end
    with
        member this.M2{off}() = 1

type H() =
    member this.M1{on}() = 1
    with
        member this.M2{off}() = 1
