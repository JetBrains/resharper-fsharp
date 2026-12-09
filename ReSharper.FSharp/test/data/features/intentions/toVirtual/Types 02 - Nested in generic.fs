module Module

open System.Collections.Generic

type A() =
    member this.{caret}M(e: Dictionary<int, string>.Enumerator) = ()
