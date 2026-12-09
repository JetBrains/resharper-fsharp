module Module

type F = int -> int

type A() =
    member this.{caret}M(f: F) = f
