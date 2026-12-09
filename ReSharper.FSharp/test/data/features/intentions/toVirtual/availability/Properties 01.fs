module Module

type A() =
    member this.P1{on} with get () = 1
    member this.P2{on} with set (value: int) = () and get () = 1

    member this.Split1{on} = 1
    member this.Split1{on} with set (value: int) = ()

    {on}member{on} val{off} Auto1{on} = 1 with{off} get, set
    static member val Auto4{off} = 1

    member this.Unit1{on} = ()
    member this.Unit2{off} with set (value: unit) = ()
    member val Unit3{off} = () with get, set
    member this.Unit4{off} with get (u: unit) = 1
    member this.Unit5{off} with get (()) = 1

    member this.Item{on} with get (i: int) = "" and set (i: int) (value: string) = ()

type B() =
    abstract P: int
    default this.P = 1

    abstract Q: int
    default val Q{off} = 1

type C() =
    inherit B()

    member val P{off} = 2
    override val Q{off} = 2
