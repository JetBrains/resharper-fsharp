module Module

type A() =
    member this.{caret}M(x: int) = x
    member this.M(x: string) = x.Length
