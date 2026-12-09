module Module

[<Struct>]
type Struct =
    member this.M{off}() = 1

type Record =
    { Field: int }

    member this.M{off}() = 1

type Union =
    | Case

    member this.M{off}() = 1

exception E of int
    with member this.M{off}() = 1

type Class() =
    member this.M1{on}() = 1

type Class with
    member this.M2{off}() = 1

type System.String with
    member this.M{off}() = 1

let o =
    { new obj() with
        member this.ToString{off}() = "" }
