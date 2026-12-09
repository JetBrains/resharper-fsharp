module Module

type A() =
    member this.{caret}M<'T, 'U, 'V when 'T: struct and 'T: enum<int> and 'U: not struct and 'U: null and 'U: (new: unit -> 'U) and 'V: delegate<unit, unit>>(x: 'T, y: 'U, z: 'V) = ()
