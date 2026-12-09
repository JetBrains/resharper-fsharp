module Module

type A() =
    [<System.Obsolete>]
    member this.{caret}M() = 1
