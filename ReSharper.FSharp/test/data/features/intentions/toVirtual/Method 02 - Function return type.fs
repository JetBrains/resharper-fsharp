module Module

type A() =
    member this.{caret}M(x: int) = fun (y: int) -> x + y
