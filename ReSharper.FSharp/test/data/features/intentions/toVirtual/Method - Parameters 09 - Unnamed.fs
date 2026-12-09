module Module

type A() =
    member this.{caret}M((a: int, b: int), c: int) = a + b + c
