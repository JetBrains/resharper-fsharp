module Module

type A() =
    let mutable x = 1

    member this.{caret}P with get () = x and private set (value: int) = x <- value
