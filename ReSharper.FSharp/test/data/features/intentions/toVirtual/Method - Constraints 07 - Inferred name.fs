module Module

open System.Collections.Generic

type A<'a>() =
    member this.{caret}M(x: 'a, y, z: #IEnumerable<_>) = Seq.head z = y, x
