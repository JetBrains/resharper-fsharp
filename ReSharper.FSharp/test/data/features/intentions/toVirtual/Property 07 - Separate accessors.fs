module Module

type A() =
    member this.P = 1
    member this.M() = 1
    member this.{caret}P with set (value: int) = ()
