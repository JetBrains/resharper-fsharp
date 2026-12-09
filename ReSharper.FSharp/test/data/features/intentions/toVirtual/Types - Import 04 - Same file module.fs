module Module

module Inner =
    type T() = class end

type A() =
    member this.{caret}M() = Inner.T()
