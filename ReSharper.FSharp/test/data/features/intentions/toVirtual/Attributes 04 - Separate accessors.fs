module Module

type A() =
    member this.{caret}P = 1
    [<System.Obsolete>]
    member this.P with set (value: int) = ()
