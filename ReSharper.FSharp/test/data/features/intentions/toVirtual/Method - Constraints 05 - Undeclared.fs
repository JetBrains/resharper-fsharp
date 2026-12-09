module Module

type A() =
    member this.{caret}M<'T when 'T: equality>(x: 'T) = x < x
