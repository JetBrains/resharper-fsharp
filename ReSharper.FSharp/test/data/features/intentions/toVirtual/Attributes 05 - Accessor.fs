module Module

type A() =
    member this.{caret}P with [<System.Obsolete>] get () = 1 and set (value: int) = ()
