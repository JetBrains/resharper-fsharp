module Module

type A() =
    member this.{caret}M(x: 'T when 'T: equality) = x = x
