module Module

type A() =
    member this.{caret}Item with get (i: int) = "" and set (i: int) (value: string) = ()
