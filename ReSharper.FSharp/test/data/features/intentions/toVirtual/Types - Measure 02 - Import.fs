module Module

module Units =
    [<Measure>] type m
    [<Measure>] type s

type A() =
    member this.{caret}M(x: float<Units.m/Units.s>) = x
