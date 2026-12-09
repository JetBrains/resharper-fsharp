module Module

type A<'a>() =
    member this.{caret}P with get (i: int, j: 'a) = i, j
