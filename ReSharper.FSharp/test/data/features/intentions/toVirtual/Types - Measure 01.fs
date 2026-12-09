module Module

[<Measure>] type m
[<Measure>] type s

type A() =
    member this.{caret}M(x: float<m/s>) = x
