module Module

open System
open System.Runtime.InteropServices

type A() =
    member this.M2{on}([<ParamArray>] x: int[]) = x
    member this.M3{on}([<Optional; DefaultParameterValue(1)>] x: int) = x
    member this.M5{on}<'T when 'T: equality>(x: 'T) = x
    member this.M6{on}(x: 'T when 'T: equality) = x = x
    member this.M13{on}<'T>(x: 'T when 'T: equality) = x = x
    member this.M7{on}() = 1
    member this.M8{off}(u: unit) = 1
    member this.M9{off}(_: unit) = 1
    member this.M11{off}(()) = 1
    member this.M10{on} (x: int) () = x

type B<'a>() =
    member this.M1{on}(x) = x
    member this.M2{on}(x: 'a, y) = x, y
    member this.M3{on}(x: 'a) = x
