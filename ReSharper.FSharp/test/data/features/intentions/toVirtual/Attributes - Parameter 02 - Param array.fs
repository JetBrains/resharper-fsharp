module Module

open System

type A() =
    member this.{caret}M([<ParamArray>] xs: int[]) = xs.Length
