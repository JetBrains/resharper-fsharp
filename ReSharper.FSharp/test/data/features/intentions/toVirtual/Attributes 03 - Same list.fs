module Module

type A() =
    [<System.Obsolete; System.Diagnostics.DebuggerStepThrough>]
    member this.{caret}M() = 1
