module Module

type A() =
    member this.{caret}M(x: System.Text.StringBuilder, f: System.IO.FileInfo -> int) = x.Length
