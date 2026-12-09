namespace Ns

open System.Runtime.CompilerServices

exception E of int with
    [<{caret}Extension>]
    static member M() = ()
