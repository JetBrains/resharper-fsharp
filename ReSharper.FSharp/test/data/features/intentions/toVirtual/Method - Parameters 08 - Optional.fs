module Module

type A() =
    member this.{caret}M(x: int, ?y: int) = x + defaultArg y 0
