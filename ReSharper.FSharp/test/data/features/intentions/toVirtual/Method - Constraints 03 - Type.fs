module Module

type A() =
    member this.{caret}M<'T when 'T :> System.IDisposable>(x: 'T) = x.Dispose()
