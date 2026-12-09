module Module

type A() =
    /// Doc
    [<System.Diagnostics.DebuggerStepThrough>]
    [<System.Obsolete("Use N")>]
    member this.{caret}M() = 1
