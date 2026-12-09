module Module

open System.Runtime.InteropServices

type A() =
    member this.{caret}M([<Optional; DefaultParameterValue(1)>] x: int, y: int) = x + y
