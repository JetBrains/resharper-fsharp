module Module

open System.Runtime.InteropServices

type A() =
    member this.{caret}M(x: int, [<Optional>] [<DefaultParameterValue(2)>] y: int) = x + y
