namespace JetBrains.ReSharper.Plugins.FSharp.Tests.Intentions.Intentions

open JetBrains.ReSharper.Plugins.FSharp.Psi.Features.Intentions
open NUnit.Framework

type ToVirtualTest() =
    inherit FSharpContextActionExecuteTestBase<ToVirtualAction>()

    override x.ExtraPath = "toVirtual"

    [<Test>] member x.``Access modifier 01``() = x.DoNamedTest()
    [<Test>] member x.``Access modifier 02 - Accessor``() = x.DoNamedTest()
    [<Test>] member x.``Access modifier 03 - Auto property``() = x.DoNamedTest()

    [<Test>] member x.``Attributes - Parameter 01``() = x.DoNamedTest()
    [<Test>] member x.``Attributes - Parameter 02 - Param array``() = x.DoNamedTest()
    [<Test>] member x.``Attributes - Parameter 03 - Two lists``() = x.DoNamedTest()

    [<Test>] member x.``Attributes 01``() = x.DoNamedTest()
    [<Test>] member x.``Attributes 02 - Xml doc``() = x.DoNamedTest()
    [<Test>] member x.``Attributes 03 - Same list``() = x.DoNamedTest()
    [<Test>] member x.``Attributes 04 - Separate accessors``() = x.DoNamedTest()
    [<Test>] member x.``Attributes 05 - Accessor``() = x.DoNamedTest()

    [<Test>] member x.``Formatting 01 - Single line``() = x.DoNamedTest()
    [<Test>] member x.``Formatting 02 - Class representation``() = x.DoNamedTest()
    [<Test>] member x.``Formatting 03 - Other members``() = x.DoNamedTest()

    [<Test>] member x.``Inline 01``() = x.DoNamedTest()
    [<Test>] member x.``Inline 02 - Accessors``() = x.DoNamedTest()

    [<Test>] member x.``Method - Constraints 01``() = x.DoNamedTest()
    [<Test>] member x.``Method - Constraints 02 - Kinds``() = x.DoNamedTest()
    [<Test>] member x.``Method - Constraints 03 - Type``() = x.DoNamedTest()
    [<Test>] member x.``Method - Constraints 04 - In parameter``() = x.DoNamedTest()
    [<Test>] member x.``Method - Constraints 05 - Undeclared``() = x.DoNamedTest()
    [<Test>] member x.``Method - Constraints 06 - Inferred``() = x.DoNamedTest()
    [<Test>] member x.``Method - Constraints 07 - Inferred name``() = x.DoNamedTest()

    [<Test>] member x.``Method - Parameters 01``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 02 - Curried``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 03 - Curried tuples``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 04 - Curried unit``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 05 - Function``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 06 - Tuple``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 07 - Struct tuple``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 08 - Optional``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 09 - Unnamed``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 10 - Keyword name``() = x.DoNamedTest()
    [<Test>] member x.``Method - Parameters 11 - Type abbreviation``() = x.DoNamedTest()

    [<Test>] member x.``Method - Type parameters 01``() = x.DoNamedTest()
    [<Test>] member x.``Method - Type parameters 02 - Generic type``() = x.DoNamedTest()
    [<Test>] member x.``Method - Type parameters 03 - Implicit``() = x.DoNamedTest()
    [<Test>] member x.``Method - Type parameters 04 - Shadowed``() = x.DoNamedTest()
    [<Test>] member x.``Method - Type parameters 05 - Measure``() = x.DoNamedTest()
    [<Test>] member x.``Method - Type parameters 06 - Inferred``() = x.DoNamedTest()
    [<Test>] member x.``Method - Type parameters 07 - Inferred name``() = x.DoNamedTest()

    [<Test>] member x.``Method 01``() = x.DoNamedTest()
    [<Test>] member x.``Method 02 - Function return type``() = x.DoNamedTest()
    [<Test>] member x.``Method 03 - Overloads``() = x.DoNamedTest()

    [<Test>] member x.``Property - Auto 01``() = x.DoNamedTest()
    [<Test>] member x.``Property - Auto 02 - Getter``() = x.DoNamedTest()
    [<Test>] member x.``Property - Auto 03 - Attributes``() = x.DoNamedTest()

    [<Test>] member x.``Property - Indexer 01``() = x.DoNamedTest()
    [<Test>] member x.``Property - Indexer 02 - Setter``() = x.DoNamedTest()
    [<Test>] member x.``Property - Indexer 03 - Parameters``() = x.DoNamedTest()
    [<Test>] member x.``Property - Indexer 04 - Accessor access modifier``() = x.DoNamedTest()

    [<Test>] member x.``Property 01``() = x.DoNamedTest()
    [<Test>] member x.``Property 02 - Accessors``() = x.DoNamedTest()
    [<Test>] member x.``Property 03 - Setter``() = x.DoNamedTest()
    [<Test>] member x.``Property 04 - Function type``() = x.DoNamedTest()
    [<Test>] member x.``Property 05 - Event type``() = x.DoNamedTest()
    [<Test>] member x.``Property 06 - Tuple setter``() = x.DoNamedTest()
    [<Test>] member x.``Property 07 - Separate accessors``() = x.DoNamedTest()

    [<Test>] member x.``Signature 01``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 02 - Property``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 03 - Auto property``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 04 - Accessor access modifier``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 05 - Different accessors``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 06 - Parameter name``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 07 - No implementation``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 08 - Not in signature``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 09 - Virtual in signature``() = x.DoNamedTestWithSignature()
    [<Test>] member x.``Signature 10 - Virtual in implementation``() = x.DoNamedTestWithSignature()
    [<Test; Explicit>] member x.``Signature 11 - Indexer``() = x.DoNamedTestWithSignature() // todo: an indexer signature is a method

    [<Test>] member x.``Types - Import 01 - Return type``() = x.DoNamedTest()
    [<Test>] member x.``Types - Import 02 - Parameters``() = x.DoNamedTest()
    [<Test>] member x.``Types - Import 03 - Nested type``() = x.DoNamedTest()
    [<Test>] member x.``Types - Import 04 - Same file module``() = x.DoNamedTest()
    [<Test>] member x.``Types - Import 05 - Property``() = x.DoNamedTest()
    [<Test>] member x.``Types - Import 06 - Curried``() = x.DoNamedTest()

    [<Test>] member x.``Types - Measure 01``() = x.DoNamedTest()
    [<Test>] member x.``Types - Measure 02 - Import``() = x.DoNamedTest()

    [<Test; Explicit>] member x.``Types 01 - Backticks``() = x.DoNamedTest() // todo: the printed type name loses the backticks
    [<Test; Explicit>] member x.``Types 02 - Nested in generic``() = x.DoNamedTest() // todo: printed as Enumerator<int, string>

    [<Test>] member x.``Xml doc 01``() = x.DoNamedTest()


type ToVirtualAvailabilityTest() =
    inherit FSharpContextActionAvailabilityTestBase<ToVirtualAction>()

    override x.ExtraPath = "toVirtual"

    [<Test>] member x.``Class 01``() = x.DoNamedTest()
    [<Test>] member x.``Class 02``() = x.DoNamedTest()
    [<Test>] member x.``Parameters 01``() = x.DoNamedTest()
    [<Test>] member x.``Properties 01``() = x.DoNamedTest()
    [<Test>] member x.``Types 01``() = x.DoNamedTest()
