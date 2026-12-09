module Module

type A() =
    member this.{caret}P with inline get () = 1 and inline private set (value: int) = ()
