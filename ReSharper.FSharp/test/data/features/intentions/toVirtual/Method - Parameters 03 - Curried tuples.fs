module Module

type A() =
    member this.{caret}M (x: int, y: string) (z: int) = x + y.Length + z
