module Module

type A() =
    member this.{caret}E = Event<int>().Publish
