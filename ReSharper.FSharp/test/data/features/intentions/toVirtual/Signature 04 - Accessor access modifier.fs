module Module

type A() =
    member this.P with get () = 1 and private set (value: int) = ()
