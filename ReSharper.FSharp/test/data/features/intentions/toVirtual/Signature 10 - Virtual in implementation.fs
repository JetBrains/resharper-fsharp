module Module

type A() =
    abstract M: x: int -> int
    default this.M(x: int) = x + 1
