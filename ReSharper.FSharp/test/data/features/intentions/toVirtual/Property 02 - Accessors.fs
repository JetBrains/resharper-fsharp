module Module

type A() =
    member this.{caret}P
        with get () = 1
        and set (value: int) = ()
