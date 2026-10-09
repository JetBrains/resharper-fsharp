module rec JetBrains.ReSharper.Plugins.FSharp.Tests.Common.ItemsContainerTest

open System
open System.Collections.Generic
open System.IO
open System.Linq
open System.Text.RegularExpressions
open JetBrains.Application.Components
open JetBrains.Diagnostics
open JetBrains.Lifetimes
open JetBrains.Platform.MsBuildHost.Models
open JetBrains.Platform.MsBuildHost.ProjectModel
open JetBrains.ProjectModel
open JetBrains.ProjectModel.ProjectsHost
open JetBrains.ProjectModel.ProjectsHost.Impl
open JetBrains.ProjectModel.ProjectsHost.MsBuild.Internal
open JetBrains.ProjectModel.ProjectsHost.MsBuild.Structure
open JetBrains.ProjectModel.Update
open JetBrains.ReSharper.Plugins.FSharp.ProjectModel
open JetBrains.ReSharper.Plugins.FSharp.ProjectModel.Host.ProjectItems.ItemsContainer
open JetBrains.ReSharper.Plugins.FSharp.Util
open JetBrains.TestFramework
open JetBrains.Util
open JetBrains.Util.Logging
open Moq

type Assert = NUnit.Framework.Assert
type TestAttribute = NUnit.Framework.TestAttribute
type ExplicitAttribute = NUnit.Framework.ExplicitAttribute
type TestFixtureAttribute = NUnit.Framework.TestFixtureAttribute

let projectDirectory = VirtualFileSystemPath.Parse(@"C:\Solution\Project", InteractionContext.SolutionContext)
let solutionMark = SolutionMarkFactory(EmptyImmutableEnumerableObject<ISolutionConfigurationDefaults>.Instance).Create(projectDirectory.Combine("Solution.sln"))
let projectMark = DummyProjectMark(solutionMark, "Project", Guid.Empty, projectDirectory.Combine("Project.fsproj"))

let projectPath (relativePath: string) = projectDirectory / relativePath


let (|NormalizedPath|) (path: VirtualFileSystemPath) =
    path.MakeRelativeTo(projectDirectory).NormalizeSeparators(FileSystemPathEx.SeparatorStyle.Unix)

let (|AbsolutePath|) (path: VirtualFileSystemPath) =
    path.MakeAbsoluteBasedOn(projectDirectory)

let removeIdentities path =
    Regex.Replace(path, @"\[\d+\]", String.Empty)


let createContainerWithParts (parts: (RdProjectProperty list * AnItem list) list) writer =
    let container = LoggingFSharpItemsContainer(writer, createRefresher writer)
    let createRdProject (properties: RdProjectProperty list, items: AnItem list) =
        let rdItems =
            items |> List.map (fun item ->
                let evaluatedInclude = removeIdentities item.EvaluatedInclude
                let metadata =
                    match item.Link with
                    | null -> []
                    | link -> [RdProjectMetadata("Link", link, null, null, false)]
                RdProjectItem(item.ItemType, evaluatedInclude, String.Empty, item.FromWildcard, item.Origin, metadata.ToList(id)))
        RdProject(properties.ToList(id), rdItems.ToList(id), List(), List(), List(), List(), List())

    let rdProjects = parts |> List.map createRdProject
    let projectProperties = FSharpProjectPropertiesFactory.CreateProjectProperties(List())
    let projectDescriptor = ProjectDescriptor.CreateByProjectName(Guid.NewGuid(), projectProperties, null, projectMark.Name)

    let projectLoadResult = RdProjectLoadResult(RdProjectId(0), rdProjects.ToList(id), null, null, null, RdDesignTimeBuildStatus.Done, ProjectCacheMissReason.CacheDisabled)
    let msBuildProject = MsBuildProject(AllowEverythingScheme.Instance, projectMark.Location, Dictionary(), List(), projectLoadResult)
    (container :> IFSharpItemsContainer).OnProjectLoaded(projectMark, projectDescriptor, msBuildProject)
    container

let createContainer items writer =
    createContainerWithParts [[], items] writer

let targetFramework identifier version =
    [ RdProjectProperty("TargetFrameworkIdentifier", identifier)
      RdProjectProperty("TargetFrameworkVersion", version) ]


let createRefresher (writer: TextWriter) =
    { new IFSharpItemsContainerRefresher with
        member x.RefreshProject(_, initial) =
            if not initial then writer.WriteLine("Refresh whole project")

        member x.RefreshFolder(_, NormalizedPath path, id) =
            writer.WriteLine(sprintf "Refresh %s[%O]" path id)

        member x.UpdateFile(_, NormalizedPath path) =
            writer.WriteLine(sprintf "Update view %s" path)

        member x.UpdateFolder(_, NormalizedPath path, id) =
            writer.WriteLine(sprintf "Update view %s[%O]" path id)

        member x.ReloadProject(projectMark) =
            writer.WriteLine(sprintf "Reload project %s" projectMark.Name)

        member x.SelectItem(_, _) = () }


let createViewFile path (solutionItems: IDictionary<VirtualFileSystemPath, IProjectItem>) =
    FSharpViewFile(getOrCreateFile path solutionItems)

let createViewFolder path id solutionItems =
    FSharpViewFolder (getOrCreateFolder path solutionItems, { Identity = id })

let getOrCreateFile (AbsolutePath path) solutionItems: IProjectFile =
    solutionItems.GetOrCreateValue(path, fun () ->

    let file = Mock<IProjectFile>()
    file.Setup(fun x -> x.Name).Returns(path.Name) |> ignore
    file.Setup(fun x -> x.Location).Returns(path) |> ignore
    file.Setup(fun x -> x.ParentFolder).Returns(getOrCreateFolder path.Parent solutionItems) |> ignore
    file.Setup(fun x -> x.GetProject()).Returns(fun _ ->
        getOrCreateFolder projectDirectory solutionItems :?> _) |> ignore
    file.Object :> IProjectItem) :?> _


let getOrCreateFolder (AbsolutePath path) solutionItems: IProjectFolder =
    solutionItems.GetOrCreateValue(path, fun () ->

    let solution = Mock<ISolution>()
    solution.Setup(fun x -> x.FindProjectItemsByLocation(It.IsAny()))
        .Returns(fun path -> [solutionItems.TryGetValue(path)].AsCollection()) |> ignore

    let folder = Mock<IProjectFolder>()
    folder.Setup(fun x -> x.Name).Returns(path.Name) |> ignore
    folder.Setup(fun x -> x.Location).Returns(path) |> ignore
    folder.Setup(fun x -> x.ParentFolder).Returns(fun _ -> getOrCreateFolder path.Parent solutionItems) |> ignore
    folder.Setup(fun x -> x.GetSolution()).Returns(solution.Object) |> ignore
    folder.Setup(fun x -> x.GetProject()).Returns(fun _ ->
        getOrCreateFolder projectDirectory solutionItems :?> _) |> ignore

    if path.Equals(projectDirectory) then
        let project = folder.As<IProject>()
        project.Setup(fun x -> x.GetData(ProjectsHostExtensions.ProjectMarkKey)).Returns(projectMark) |> ignore

    folder.Object :> IProjectItem) :?> _


let createViewItems solutionItems (item: AnItem) : seq<FSharpViewItem> = seq {
    let components = item.EvaluatedInclude.Split('/')

    let mutable path = projectDirectory
    for itemComponent in Seq.take (components.Length - 1) components do
        let matched = Regex.Match(itemComponent, @"(?<name>\w+)\[(?<identity>\d+)\]")
        Assert.IsTrue(matched.Success)

        let name = matched.Groups["name"].Value
        let id = Int32.Parse(matched.Groups["identity"].Value)
        path <- path.Combine(name)

        yield createViewFolder path id solutionItems

    path <- path.Combine(Array.last components |> removeIdentities)
    yield
        match item.ItemType with
        | Folder -> createViewFolder path 1 solutionItems
        | _ -> createViewFile path solutionItems }


let createItem itemType evaluatedInclude =
    { ItemType = itemType; EvaluatedInclude = evaluatedInclude; Link = null
      Origin = RdThisProjectItemOrigin(); FromWildcard = Nullable(false) }

let link link item =
    { item with Link = link }

let imported item =
    { item with Origin = RdImportedProjectItemOrigin("Imported.props") }

let wildcard item =
    { item with FromWildcard = Nullable(true) }

let evaluated item =
    { item with Origin = RdEvaluatedProjectItemOrigin(); FromWildcard = Nullable() }


[<TestFixture>]
type FSharpItemsContainerTest() =
    inherit BaseTestNoShell()

    let eq a b = a = b

    override x.RelativeTestDataPath = "common/itemsContainer"

    [<Test>]
    member x.``Initialization 01``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "Folder[1]/SubFolder[1]/File1"
              createItem "Compile" "Folder[1]/SubFolder[1]/File2"
              createItem "Compile" "Folder[1]/OtherSubFolder[1]/Data[1]/File3"
              createItem "Compile" "Folder[1]/File4"
              createItem "Compile" "File5"
              createItem "Compile" "Folder[2]/SubFolder[2]/File6"
              createItem "Compile" "Folder[2]/SubFolder[2]/File7"
              createItem "Compile" "File8" ])

    [<Test>]
    member x.``Initialization 02 - CompileBefore``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile"       "File2"
              createItem "CompileBefore" "File1" ])

    [<Test>]
    member x.``Initialization 03 - CompileBefore folder``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile"       "Folder[1]/File2"
              createItem "Compile"       "File3"
              createItem "CompileBefore" "Folder[1]/File1"
              createItem "Compile"       "File4" ])

    [<Test>]
    member x.``Initialization 04 - CompileBefore, CompileAfter``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile"       "File3"
              createItem "CompileAfter"  "File4"
              createItem "CompileBefore" "File1"
              createItem "CompileAfter"  "File5"
              createItem "CompileBefore" "File2" ])

    [<Test>]
    member x.``Initialization 05 - CompileBefore, CompileAfter, folders``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile"       "Folder[1]/File3"
              createItem "CompileAfter"  "Folder[1]/File4"
              createItem "CompileBefore" "File1"
              createItem "CompileAfter"  "File5"
              createItem "CompileBefore" "Folder[1]/File2" ])

    [<Test>]
    member x.``Initialization 06 - CompileBefore, folders``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile"       "File3"
              createItem "Compile"       "Folder[2]/File4"
              createItem "Compile"       "File5"
              createItem "CompileBefore" "File1"
              createItem "CompileBefore" "Folder[1]/File2"
              createItem "CompileAfter"  "Folder[3]/File6"
              createItem "CompileAfter"  "File7" ])

    [<Test>]
    member x.``Initialization 07 - Linked files``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile"      "File1"
              createItem "Compile"      "..\\ExternalFolder\\File2"
              createItem "Compile"      "..\\ExternalFolder\\File3" |> link "File3"
              createItem "CompileAfter" "..\\ExternalFolder\\File4" |> link "LinkFolder\\File4"
              createItem "Compile"      "..\\ExternalFolder\\File5" |> link "LinkFolder\\File5" ])

    [<Test>]
    member x.``Initialization 08 - Empty folders``() =
        x.DoContainerInitializationTest(
            [ createItem "Compile" "File1"
              createItem "Folder"  "Empty1[1]"
              createItem "Compile" "File2"
              createItem "Compile" "Folder[1]/File3"
              createItem "Folder"  "Folder[1]/Empty2[1]"
              createItem "Compile" "Folder[1]/File4"
              createItem "Compile" "File5"
              createItem "Folder"  "Folder[2]/Empty3[1]" ])

    [<Test>]
    member x.``Add file 01 - Empty project``() =
        x.DoContainerModificationTest(([]: string list),
            fun container _ ->
                container.OnAddFile("Compile", "File1", null, None))

    [<Test>]
    member x.``Add file 02 - No relative``() =
        x.DoContainerModificationTest(([]: string list),
            fun container _ ->
                container.OnAddFile("Compile", "Folder/Subfolder/File1", null, None))

    [<Test>]
    member x.``Add file 03 - Split folders top level``() =
        x.DoAddFileRelativeToTests(
            [ "Folder[1]/File1"
              "Folder[1]/File2" ],
            "File3",
            "Folder/File2",
            "Folder/File1")

    [<Test>]
    member x.``Add file 04 - Split nested folders``() =
        x.DoAddFileRelativeToTests(
            [ "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/SubFolder[1]/File2" ],
            "Folder/File3",
            "Folder/SubFolder/File2",
            "Folder/SubFolder/File1")

    [<Test>]
    member x.``Add file 05 - Split nested folders, add folders``() =
        x.DoAddFileRelativeToTests(
            [ "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/SubFolder[1]/File2"
              "Folder[1]/Another[1]/SubFolder[1]/File3"
              "Folder[1]/File4" ],
            "Folder/Another/SubFolder/File5",
            "Folder/SubFolder/File2",
            "Folder/SubFolder/File1")

    [<Test>]
    member x.``Add file 06 - Add relative folders``() =
        x.DoAddFileRelativeToTests(
            [ "Folder[1]/SubFolder[1]/File1"],
            "Folder/Another/File2",
            null,
            "Folder/SubFolder/File1")

    [<Test>]
    member x.``Add file 07 - Top level``() =
        x.DoAddFileRelativeToTests(
            [ "File1"
              "File2"
              "File3"
              "File4"
              "File5" ],
            "File6",
            "File4",
            "File3")

    [<Test>]
    member x.``Add file 08 - Top level, add folders``() =
        x.DoAddFileRelativeToTests(
            [ "File1"
              "File2"
              "File3"
              "File4"
              "File5" ],
            "Folder/File6",
            "File4",
            "File3")

    [<Test>]
    member x.``Add file 09 - No relative, refresh``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"],
            fun container _ ->
                container.OnAddFile("Compile", "Folder/Subfolder/File1", null, None))

    [<Test>]
    member x.``Add file 10 - No relative, refresh nested``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File2" ],
            fun container _ ->
                container.OnAddFile("Compile", "Folder/Subfolder/Another/File1", null, None))

    [<Test>]
    member x.``Add file 11 - Before first file in folder``() =
        x.DoAddFileRelativeBeforeTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "File4" ],
            "File5",
            "Folder/File3")

    [<Test>]
    member x.``Add file 12 - Before first file in nested folder``() =
        x.DoAddFileRelativeBeforeTest(
            [ "File1"
              "File2"
              "Folder[1]/Subfolder[1]/File3"
              "File4" ],
            "File5",
            "Folder/Subfolder/File3")

    [<Test>]
    member x.``Add file 13 - Before first file in nested folders``() =
        x.DoAddFileRelativeBeforeTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "Folder[1]/Subfolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "Folder/File7",
            "Folder/Subfolder/File4")

    [<Test>]
    member x.``Add file 14 - Before first file in nested folders, different parent``() =
        x.DoAddFileRelativeBeforeTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "Folder[1]/Subfolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "Folder/Another/File7",
            "Folder/Subfolder/File4")

    [<Test>]
    member x.``Add file 15 - Before first file in nested folder, different parent``() =
        x.DoAddFileRelativeBeforeTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "Folder[1]/Subfolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "Another/Subfolder/File7",
            "Folder/Subfolder/File4")

    [<Test>]
    member x.``Add file 16 - Split nested folders``() =
        x.DoAddFileRelativeToTests(
            [ "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/SubFolder[1]/File2" ],
            "File3",
            "Folder/SubFolder/File2",
            "Folder/SubFolder/File1")

    [<Test>]
    member x.``Add file 17 - Split nested folders``() =
        x.DoAddFileRelativeToTests(
            [ "Folder[1]/File1"
              "Folder[1]/File2"
              "Folder[1]/SubFolder[1]/File3"
              "Folder[1]/File4" ],
            "File5",
            "Folder/SubFolder/File3",
            "Folder/File2")

    [<Test>]
    member x.``Add file 18 - Split nested folders``() =
        x.DoAddFileRelativeToTests(
            [ "File1"
              "Folder[1]/File2"
              "Folder[1]/File3"
              "Folder[1]/SubFolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "File7",
            "Folder/SubFolder/File4",
            "Folder/File3")

    [<Test>]
    member x.``Add file 19 - After last file in folder``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "File4" ],
            "File5",
            "Folder/File3")

    [<Test>]
    member x.``Add file 20 - After last file in folder``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "File2"
              "Folder[1]/Subfolder[1]/File3"
              "File4" ],
            "File5",
            "Folder/Subfolder/File3")

    [<Test>]
    member x.``Add file 21 - After last file in nested folder``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "Folder[1]/Subfolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "Folder/File7",
            "Folder/Subfolder/File4")

    [<Test>]
    member x.``Add file 22 - After last file in nested folder, different parent``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "Folder[1]/Subfolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "Folder/Another/File7",
            "Folder/Subfolder/File4")

    [<Test>]
    member x.``Add file 23 - After last file in nested folder, different parent``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "File2"
              "Folder[1]/File3"
              "Folder[1]/Subfolder[1]/File4"
              "Folder[1]/File5"
              "File6" ],
            "Another/Subfolder/File7",
            "Folder/Subfolder/File4")

    [<Test>]
    member x.``Add file 24 - After last file before parent folder``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "Folder[1]/File2" ],
            "Folder/File3",
            "File1")

    [<Test>]
    member x.``Add file 25 - After last file before nested parent folders``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "Folder[1]/Sub[1]/File2" ],
            "Folder/File3",
            "File1")

    [<Test>]
    member x.``Add file 26 - Before first file after parent folder``() =
        x.DoAddFileRelativeBeforeTest(
            [ "Folder[1]/File1"
              "File2" ],
            "Folder/File3",
            "File2")

    [<Test>]
    member x.``Add file 27 - Before first file after nested parent folders``() =
        x.DoAddFileRelativeBeforeTest(
            [ "Folder[1]/Sub[1]/File1"
              "File2" ],
            "Folder/File3",
            "File2")

    [<Test>]
    member x.``Add file 28 - Before first file after nested parent folders``() =
        x.DoAddFileRelativeBeforeTest(
            [ "Folder[1]/Sub[1]/File1"
              "File2" ],
            "Folder/Sub/File3",
            "File2")

    [<Test>]
    member x.``Add file 29 - After last file before parent folder``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "Folder[1]/Sub[1]/File2" ],
            "Folder/Sub/File3",
            "File1")

    [<Test>]
    member x.``Add file 30 - After last file before nested parent folder, different parent``() =
        x.DoAddFileRelativeAfterTest(
            [ "File1"
              "Folder[1]/Sub[1]/File2" ],
            "Folder/Another/File3",
            "File1")

    [<Test>]
    member x.``Add file 31 - Before first file after nested parent folder, different parent``() =
        x.DoAddFileRelativeBeforeTest(
            [ "Folder[1]/Sub[1]/File1"
              "File2" ],
            "Folder/Another/File3",
            "File2")

    [<Test>]
    member x.``Remove file 01 - Top level``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/Subfolder[1]/File1"
              "Folder[1]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "File1"))

    [<Test>]
    member x.``Remove file 02 - Remove file in subfolder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/Subfolder/File1"))

    [<Test>]
    member x.``Remove file 03 - Remove file in nested subfolder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/Subfolder[1]/File1"
              "Folder[1]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/Subfolder/Subfolder/File1"))

    [<Test>]
    member x.``Remove file 04 - Remove empty splitted folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"
              "File3"
              "Folder[2]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/File2"))

    [<Test>]
    member x.``Remove file 05 - Remove empty splitted folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"
              "File3"
              "Folder[2]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/File4"))

    [<Test>]
    member x.``Remove file 06 - Join splitted folders``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/Subfolder[1]/File1"
              "Folder[1]/File2"
              "Folder[1]/Subfolder[2]/File3"
              "Folder[1]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/File2"))

    [<Test>]
    member x.``Remove file 07 - Remove nested empty splitted folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File2"
              "File3"
              "Folder[2]/SubFolder[2]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/SubFolder/File4"))

    [<Test>]
    member x.``Remove file 08 - Remove empty splitted folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"
              "File3"
              "Folder[2]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/File2"))

    [<Test>]
    member x.``Remove file 09 - Remove nested empty splitted folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File2"
              "File3"
              "Folder[2]/SubFolder[2]/File4" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Folder/SubFolder/File2"))

    [<Test>]
    member x.``Remove file 10 - Remove splitted folder and join relative splitted``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File2"
              "Another[1]/File3"
              "Folder[2]/SubFolder[2]/File4"
              "Another[2]/File5" ],
            fun container _ ->
                container.OnRemoveFile("Compile", "Another/File3"))

    [<Test>]
    member x.``Remove folder 01 - Remove multi-part folder with nested split folder``() =
        // Mirrors the FSharpProjectTree fixture: 'Folder' is split into two parts and its 'Sub'
        // subfolder is split too. Removing the whole folder must drop every part and nested item.
        x.DoContainerModificationTest(
            [ "Folder[1]/File1"
              "Folder[1]/File2"
              "File3"
              "Folder[2]/File4"
              "Folder[2]/Sub[1]/Class1"
              "Folder[2]/File5"
              "Folder[2]/Sub[2]/Class2" ],
            fun container writer ->
                writer.WriteLine("Remove folder 'Folder':")
                container.OnRemoveFolder("Folder"))

    [<Test>]
    member x.``Remove folder 02 - Removing a separator joins the split folder``() =
        // Deleting the whole 'Sep' folder that sat between the two Folder1 parts makes them
        // adjacent, so Folder1 is joined into a single part.
        x.DoContainerModificationTest(
            [ "Folder1[1]/File1"
              "Sep[1]/FileS"
              "Folder1[2]/File2" ],
            fun container writer ->
                writer.WriteLine("Remove folder 'Sep':")
                container.OnRemoveFolder("Sep"))

    [<Test>]
    member x.``Modification 01 - Move file``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/File4" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder/File4' after 'File1':")
                container.OnRemoveFile("Compile", "Folder/File4")
                container.OnAddFile("Compile", "File4", "File1", Some RelativeToType.After))

    // Moving a WHOLE folder is decomposed by the platform (HostMoveAction) into a single
    // OnRemoveFolder (which drops the folder and its whole subtree) followed by per-file Add
    // operations. To keep the items in their original order the reference item is advanced to
    // the previously added file after each add (see HostMoveAction.Commit).
    //
    // Moving a single PART of a split folder is decomposed into per-file Remove + Add (removing
    // the folder would drop the other parts too), again with the reference advanced.

    [<Test>]
    member x.``Move folder 01 - Move non-split folder before top level file``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"
              "Folder[1]/File3"
              "Folder[1]/File4"
              "File5" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder' before 'File1':")
                container.OnRemoveFolder("Folder")
                container.OnAddFile("Compile", "Folder/File2", "File1", Some RelativeToType.Before)
                container.OnAddFile("Compile", "Folder/File3", "Folder/File2", Some RelativeToType.After)
                container.OnAddFile("Compile", "Folder/File4", "Folder/File3", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 02 - Move non-split folder after top level file``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"
              "Folder[1]/File3"
              "Folder[1]/File4"
              "File5" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder' after 'File5':")
                container.OnRemoveFolder("Folder")
                container.OnAddFile("Compile", "Folder/File2", "File5", Some RelativeToType.After)
                container.OnAddFile("Compile", "Folder/File3", "Folder/File2", Some RelativeToType.After)
                container.OnAddFile("Compile", "Folder/File4", "Folder/File3", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 03 - Join split folder parts``() =
        // Folder is split into two parts by 'Another'. Moving the second part up next to the
        // first part should merge the parts into one.
        x.DoContainerModificationTest(
            [ "Folder[1]/File1"
              "Another[1]/File2"
              "Folder[2]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder(2)' before 'Another':")
                container.OnRemoveFile("Compile", "Folder/File3")
                container.OnAddFile("Compile", "Folder/File3", "Another/File2", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 04 - Join split folder parts, multiple files``() =
        x.DoContainerModificationTest(
            [ "Folder[1]/File1"
              "Another[1]/File2"
              "Folder[2]/File3"
              "Folder[2]/File4" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder(2)' before 'Another':")
                container.OnRemoveFile("Compile", "Folder/File3")
                container.OnRemoveFile("Compile", "Folder/File4")
                container.OnAddFile("Compile", "Folder/File3", "Another/File2", Some RelativeToType.Before)
                container.OnAddFile("Compile", "Folder/File4", "Folder/File3", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 05 - Move nested folder before top level file``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/Sub[1]/File2"
              "Folder[1]/Sub[1]/File3"
              "File4" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder' before 'File1':")
                container.OnRemoveFolder("Folder")
                container.OnAddFile("Compile", "Folder/Sub/File2", "File1", Some RelativeToType.Before)
                container.OnAddFile("Compile", "Folder/Sub/File3", "Folder/Sub/File2", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 06 - Join split nested folder parts``() =
        x.DoContainerModificationTest(
            [ "Folder[1]/Sub[1]/File1"
              "Another[1]/File2"
              "Folder[2]/Sub[2]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder(2)' before 'Another':")
                container.OnRemoveFile("Compile", "Folder/Sub/File3")
                container.OnAddFile("Compile", "Folder/Sub/File3", "Another/File2", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 07 - Merge split folder containing nested folder``() =
        // Folder1 (with nested 'Nested') is split by Folder2. Moving the second Folder1 part above
        // Folder2 merges it back into the first part.
        x.DoContainerModificationTest(
            [ "Folder1[1]/Nested[1]/File1"
              "Folder2[1]/File2"
              "Folder1[2]/Nested[2]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(2)' before 'Folder2':")
                container.OnRemoveFile("Compile", "Folder1/Nested/File3")
                container.OnAddFile("Compile", "Folder1/Nested/File3", "Folder2/File2", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 08 - Merge nested folder, outer part remains``() =
        // Move only the nested 'Nested' part after File1. It merges with the first 'Nested' part;
        // the second Folder1 part keeps File4 and stays split.
        x.DoContainerModificationTest(
            [ "Folder1[1]/Nested[1]/File1"
              "Folder2[1]/File2"
              "Folder1[2]/Nested[2]/File3"
              "Folder1[2]/File4" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(2)/Nested' after 'Folder1/Nested/File1':")
                container.OnRemoveFile("Compile", "Folder1/Nested/File3")
                container.OnAddFile("Compile", "Folder1/Nested/File3", "Folder1/Nested/File1", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 09 - Merge nested folder, empty outer part removed``() =
        // Move the nested 'Nested' part after File1. It merges, and the now-empty second Folder1
        // part is removed.
        x.DoContainerModificationTest(
            [ "Folder1[1]/Nested[1]/File1"
              "Folder2[1]/File2"
              "Folder1[2]/Nested[2]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(2)/Nested' after 'Folder1/Nested/File1':")
                container.OnRemoveFile("Compile", "Folder1/Nested/File3")
                container.OnAddFile("Compile", "Folder1/Nested/File3", "Folder1/Nested/File1", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 10 - Merge nested folder joins both folders' parts``() =
        // Removing the second Folder1 part (after moving its nested file out) makes the two
        // Folder2 parts adjacent, so both Folder1 and Folder2 split parts merge.
        x.DoContainerModificationTest(
            [ "Folder1[1]/Nested[1]/File1"
              "Folder2[1]/File2"
              "Folder1[2]/Nested[2]/File3"
              "Folder2[2]/File4" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(2)/Nested' after 'Folder1/Nested/File1':")
                container.OnRemoveFile("Compile", "Folder1/Nested/File3")
                container.OnAddFile("Compile", "Folder1/Nested/File3", "Folder1/Nested/File1", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 11 - Merge split folder by moving first part down``() =
        // Reverse direction of case 07: move the first part down past the separator so it merges
        // into the second part.
        x.DoContainerModificationTest(
            [ "Folder1[1]/File1"
              "Folder2[1]/File2"
              "Folder1[2]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(1)' after 'Folder2':")
                container.OnRemoveFile("Compile", "Folder1/File1")
                container.OnAddFile("Compile", "Folder1/File1", "Folder2/File2", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 12 - Merge outer parts of a three-part folder``() =
        // Folder1 is split into three parts. Moving the third part next to the first merges those
        // two, leaving the middle part still split off.
        x.DoContainerModificationTest(
            [ "Folder1[1]/File1"
              "A[1]/FileA"
              "Folder1[2]/File2"
              "B[1]/FileB"
              "Folder1[3]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(3)' before 'A':")
                container.OnRemoveFile("Compile", "Folder1/File3")
                container.OnAddFile("Compile", "Folder1/File3", "A/FileA", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 13 - Relocate a folder part without merging``() =
        // Move a part to a spot not adjacent to the other part: the folder stays split, relocated.
        x.DoContainerModificationTest(
            [ "Folder1[1]/File1"
              "Folder2[1]/File2"
              "Folder1[2]/File3"
              "File4" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(1)' after 'File4':")
                container.OnRemoveFile("Compile", "Folder1/File1")
                container.OnAddFile("Compile", "Folder1/File1", "File4", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 14 - Renumber part identities when moving a middle part``() =
        // Folder1 is split into three parts. Moving the middle part (2) before the first part
        // removes the middle part and renumbers the trailing part's identity from [3] to [2].
        x.DoContainerModificationTest(
            [ "Folder1[1]/File1"
              "A[1]/FileA"
              "Folder1[2]/File2"
              "B[1]/FileB"
              "Folder1[3]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder1(2)' before 'Folder1(1)':")
                container.OnRemoveFile("Compile", "Folder1/File2")
                container.OnAddFile("Compile", "Folder1/File2", "Folder1/File1", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 15 - Moving a separating folder joins the folder it split``() =
        // 'Sep' is a non-split folder sitting between the two Folder1 parts. Moving it out is done
        // by moving its file (like every folder move); the emptied source 'Sep' part is dropped so
        // the two Folder1 parts become adjacent and join into a single part.
        x.DoContainerModificationTest(
            [ "Folder1[1]/File1"
              "Sep[1]/FileS"
              "Folder1[2]/File2" ],
            fun container writer ->
                writer.WriteLine("Move 'Sep' after 'Folder1(2)':")
                container.OnRemoveFile("Compile", "Sep/FileS")
                container.OnAddFile("Compile", "Sep/FileS", "Folder1/File2", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 16 - Move whole folder with nested subfolder``() =
        // Moving a whole folder is done by moving its files one by one in container order. The
        // interleaved subfolder keeps its place in the order and the emptied source folder is not
        // left behind as a ghost.
        x.DoContainerModificationTest(
            [ "File0"
              "Folder[1]/File1"
              "Folder[1]/Sub[1]/File2"
              "Folder[1]/File3" ],
            fun container writer ->
                writer.WriteLine("Move 'Folder' before 'File0':")
                container.OnRemoveFile("Compile", "Folder/File1")
                container.OnAddFile("Compile", "Folder/File1", "File0", Some RelativeToType.Before)
                container.OnRemoveFile("Compile", "Folder/Sub/File2")
                container.OnAddFile("Compile", "Folder/Sub/File2", "Folder/File1", Some RelativeToType.After)
                container.OnRemoveFile("Compile", "Folder/File3")
                container.OnAddFile("Compile", "Folder/File3", "Folder/Sub/File2", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 17 - Move empty folder``() =
        // An empty folder holds no files, so it is moved as a whole folder (remove + add), not file
        // by file. It is created first (empty folders only exist once explicitly added), then moved.
        x.DoContainerModificationTest(
            [ "File1"
              "File2" ],
            fun container writer ->
                writer.WriteLine("Add empty 'EmptyFolder' between the files, then move it after 'File2':")
                container.OnAddFolder("EmptyFolder", "File1", Some RelativeToType.After)
                container.OnRemoveFolder("EmptyFolder")
                container.OnAddFolder("EmptyFolder", "File2", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 18 - Move empty folder before nested file``() =
        // Mimics the frontend 'move EmptyFolder before Folder(1)': the drop resolves to the first
        // file inside Folder, so the empty folder is re-added relative to a nested file while it
        // itself lives at the project root.
        x.DoContainerModificationTest(
            [ "Folder/File1"
              "Folder/File2"
              "File3" ],
            fun container writer ->
                writer.WriteLine("Create empty 'EmptyFolder' after 'File3', then move it before 'Folder/File1':")
                container.OnAddFolder("EmptyFolder", "File3", Some RelativeToType.After)
                container.OnRemoveFolder("EmptyFolder")
                container.OnAddFolder("EmptyFolder", "Folder/File1", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 19 - Move empty folder after another empty folder``() =
        // Two distinct empty folders. Moving one after the other reorders it next to the other;
        // they stay separate folders (different names).
        x.DoContainerModificationTest(
            [ "File1"
              "File2" ],
            fun container writer ->
                writer.WriteLine("Create empty 'FolderA' and 'FolderB', then move 'FolderA' after 'FolderB':")
                container.OnAddFolder("FolderA", "File1", Some RelativeToType.After)
                container.OnAddFolder("FolderB", "File2", Some RelativeToType.After)
                container.OnRemoveFolder("FolderA")
                container.OnAddFolder("FolderA", "FolderB", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 20 - Move empty folder before another empty folder``() =
        // Two adjacent empty folders. Moving the second before the first swaps their order.
        x.DoContainerModificationTest(
            [ "File1" ],
            fun container writer ->
                writer.WriteLine("Create empty 'FolderA' and 'FolderB' adjacent, then move 'FolderB' before 'FolderA':")
                container.OnAddFolder("FolderA", "File1", Some RelativeToType.After)
                container.OnAddFolder("FolderB", "FolderA", Some RelativeToType.After)
                container.OnRemoveFolder("FolderB")
                container.OnAddFolder("FolderB", "FolderA", Some RelativeToType.Before))

    [<Test>]
    member x.``Move folder 21 - Move folder with an empty subfolder``() =
        // Moving a whole folder moves its files and its empty subfolder together (the empty
        // subfolder's marker must not be left behind). Models the per-item move the seam produces.
        x.DoContainerModificationTest(
            [ "Folder/File1"
              "Folder/File2"
              "Sibling" ],
            fun container writer ->
                container.OnAddFolder("Folder/EmptySub", "Folder/File1", Some RelativeToType.After)
                writer.WriteLine("Move 'Folder' (File1, EmptySub, File2) after 'Sibling':")
                container.OnRemoveFile("Compile", "Folder/File1")
                container.OnAddFile("Compile", "Folder/File1", "Sibling", Some RelativeToType.After)
                container.OnRemoveFolder("Folder/EmptySub")
                container.OnAddFolder("Folder/EmptySub", "Folder/File1", Some RelativeToType.After)
                container.OnRemoveFile("Compile", "Folder/File2")
                container.OnAddFile("Compile", "Folder/File2", "Folder/EmptySub", Some RelativeToType.After))

    [<Test>]
    member x.``Move folder 22 - Move empty folder into another folder``() =
        // Nesting an empty folder into a sibling folder: its path changes, so it is removed and
        // re-added under the new parent.
        x.DoContainerModificationTest(
            [ "Folder/File1"
              "File2" ],
            fun container writer ->
                container.OnAddFolder("EmptyFolder", "File2", Some RelativeToType.After)
                writer.WriteLine("Move 'EmptyFolder' into 'Folder' after 'Folder/File1':")
                container.OnRemoveFolder("EmptyFolder")
                container.OnAddFolder("Folder/EmptyFolder", "Folder/File1", Some RelativeToType.After))

    [<Test>]
    member x.``GetFolderItems 01 - Files only``() =
        x.DoGetFolderItemsTest([ "Folder/File1"; "Folder/File2" ], "Folder")

    [<Test>]
    member x.``GetFolderItems 02 - Files and an empty subfolder``() =
        // The empty subfolder is an item to move too, so it appears among the files in order.
        x.DoGetFolderItemsTest(
            [ "Folder/File1"; "Folder/File2" ], "Folder",
            setup = fun container -> container.OnAddFolder("Folder/EmptySub", "Folder/File1", Some RelativeToType.After))

    [<Test>]
    member x.``GetFolderItems 03 - Only an empty subfolder``() =
        x.DoGetFolderItemsTest(
            [ "File0" ], "Outer",
            setup = fun container -> container.OnAddFolder("Outer/EmptySub", "File0", Some RelativeToType.After))

    [<Test>]
    member x.``GetFolderItems 04 - Nested subfolder with files``() =
        // A subfolder that holds files is not itself an item; its files are collected recursively.
        x.DoGetFolderItemsTest([ "Folder/Sub/File1"; "Folder/File2" ], "Folder")

    [<Test>]
    member x.``GetFolderItems 05 - Empty folder nested in a subfolder with files``() =
        x.DoGetFolderItemsTest(
            [ "Folder/Sub/File1" ], "Folder",
            setup = fun container -> container.OnAddFolder("Folder/Sub/EmptyLeaf", "Folder/Sub/File1", Some RelativeToType.After))

    [<Test>]
    member x.``GetFolderItems 06 - Split folder part collects only that part``() =
        x.DoGetFolderItemsTest([ "Folder/File1"; "Other/FileO"; "Folder/File2" ], "Folder", identity = 2)

    [<Test>]
    member x.``Create modification context 01 - No modification``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "File2"
              createItem "Compile" "File3" ])

    [<Test>]
    member x.``Create modification context 02 - Single file folder``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "Folder[1]/File2"
              createItem "Compile" "File3" ])

    [<Test>]
    member x.``Create modification context 03 - Multiple files folder``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "Folder[1]/File2"
              createItem "Compile" "Folder[1]/File3"
              createItem "Compile" "Folder[1]/File4"
              createItem "Compile" "File3" ])

    [<Test>]
    member x.``Create modification context 04 - Nested folders``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "Folder[1]/SubFolder[1]/File2"
              createItem "Compile" "Folder[1]/SubFolder[1]/File3"
              createItem "Compile" "Folder[1]/SubFolder[1]/File4"
              createItem "Compile" "File3" ])

    [<Test>]
    member x.``Create modification context 05 - Multiple nested folders``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "Folder[1]/SubFolder[1]/File2"
              createItem "Compile" "Folder[1]/SubFolder[1]/File3"
              createItem "Compile" "Folder[1]/SubFolder[1]/File4"
              createItem "Compile" "Folder[1]/File5"
              createItem "Compile" "Folder[1]/SubFolder[2]/File6"
              createItem "Compile" "File7" ])

    [<Test; Explicit("Not implemented")>]
    member x.``Create modification context 06 - CompileBefore``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile"       "Folder[1]/File3"
              createItem "CompileAfter"  "File5"
              createItem "CompileAfter"  "File6"
              createItem "CompileBefore" "File1"
              createItem "Compile"       "Folder[1]/File4"
              createItem "CompileBefore" "File2" ])

    [<Test>]
    member x.``New item context 01 - Top level files``() =
        x.DoCreateNewItemContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "File2"
              createItem "Compile" "File3" ])

    [<Test>]
    member x.``New item context 02 - Folders``() =
        x.DoCreateNewItemContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "Folder[1]/File2"
              createItem "Compile" "Folder[1]/File3"
              createItem "Compile" "File4" ])

    [<Test>]
    member x.``New item context 03 - Nested folder first``() =
        x.DoCreateNewItemContextTest(
            [ createItem "Compile" "Folder[1]/SubFolder[1]/File1"
              createItem "Compile" "Folder[1]/File2"
              createItem "Compile" "File3" ])

    [<Test>]
    member x.``New item context 04 - CompileBefore``() =
        x.DoCreateNewItemContextTest(
            [ createItem "CompileBefore" "File1"
              createItem "Compile"       "Folder[1]/File2"
              createItem "Compile"       "File3" ])

    [<Test>]
    member x.``New item context 05 - Empty folder first``() =
        x.DoCreateNewItemContextTest(
            [ createItem "Compile" "File1"
              createItem "Compile" "File2" ],
            [ "Folder" ],
            fun container -> container.OnAddFolder("Folder", "File1", Some RelativeToType.Before))

    [<Test>]
    member x.``Update 01 - Rename files``() =
        x.DoContainerModificationTest(
            [ "Folder[1]/File1"
              "File2"
              "File3"
              "Folder[1]/File4" ],
            fun container _ ->
                container.OnUpdateFile("Compile", "File2", "Compile", "NewName1")
                container.OnUpdateFile("Compile", "File3", "Compile", "NewName2"))

    [<Test>]
    member x.``Update 02 - Rename files in folder``() =
        x.DoContainerModificationTest( // todo: change to separate tests
            [ "File1"
              "Folder[1]/File2"
              "Folder[1]/File3"
              "Folder[1]/File4"
              "File5" ],
            fun container _ ->
                container.OnUpdateFile("Compile", "Folder/File2", "Compile", "Folder/NewName1")
                container.OnUpdateFile("Compile", "Folder/File3", "Compile", "Folder/NewName2")
                container.OnUpdateFile("Compile", "Folder/File4", "Compile", "Folder/NewName3"))

    [<Test>]
    member x.``Update 03 - Rename folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/SubFolder[1]/File2"
              "Folder[1]/File3"
              "Folder[1]/SubFolder[2]/File4"
              "File5" ],
            fun container _ ->
                container.OnUpdateFolder("Folder", "NewName"))

    [<Test>]
    member x.``Update 04 - Rename splitted folder``() =
        x.DoContainerModificationTest(
            [ "File1"
              "Folder[1]/File2"
              "Folder[1]/SubFolder[1]/File3"
              "Folder[1]/File4"
              "File5"
              "Folder[2]/File6"
              "Folder[2]/SubFolder/File7"
              "Folder[2]/File8" ],
            fun container _ ->
                container.OnUpdateFolder("Folder", "NewName"))

    [<Test>]
    member x.``Update 05 - Rename nested splitted folder``() =
        x.DoContainerModificationTest(
            [ "Folder[1]/SubFolder[1]/File1"
              "File2"
              "Folder[2]/SubFolder[2]/File3" ],
            fun container _ ->
                container.OnUpdateFolder("Folder/SubFolder", "Folder/NewName"))

    [<Test>]
    member x.``Update 06 - Rename nested splitted folder and splitted folder``() =
        x.DoContainerModificationTests(
            [ "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/File2"
              "File3"
              "Folder[2]/SubFolder[2]/File4" ],
            [ fun (container: LoggingFSharpItemsContainer) (writer: TextWriter) ->
                  writer.WriteLine("Rename 'Folder' to 'NewName'")
                  container.OnUpdateFolder("Folder", "NewName")
              fun container writer ->
                  writer.WriteLine("Rename 'NewName/SubFolder' to 'NewName/SubFolderNewName'")
                  container.OnUpdateFolder("NewName/SubFolder", "NewName/SubFolderNewName") ])

    [<Test>]
    member x.``Update 07 - Rename splitted folder and nested splitted folder``() =
        x.DoContainerModificationTests(
            [ "Folder[1]/SubFolder[1]/File1"
              "Folder[1]/File2"
              "File3"
              "Folder[2]/SubFolder[2]/File4" ],
            [ fun (container: LoggingFSharpItemsContainer) (writer: TextWriter) ->
                  writer.WriteLine("Rename 'Folder/SubFolder' to 'Folder/SubFolderNewName'")
                  container.OnUpdateFolder("Folder/SubFolder", "Folder/SubFolderNewName")
              fun container writer ->
                  writer.WriteLine("Rename 'Folder' to 'NewName'")
                  container.OnUpdateFolder("Folder", "NewName") ])

    [<Test>]
    member x.``Update 08 - Change item types, reload project``() =
        x.DoContainerModificationTest(
            [ createItem "CompileAfter"  "File1"
              createItem "Compile"       "File2"
              createItem "CompileBefore" "File3"
              createItem "CompileAfter"  "File4" ],
            (fun container writer ->
                 container.OnUpdateFile("Compile", "File2", "CompileBefore", "File2")
                 writer.WriteLine()
                 container.OnUpdateFile("CompileAfter", "File1", "Resource", "File1")
                 writer.WriteLine()
                 container.OnUpdateFile("CompileBefore", "File3", "CompileAfter", "File3")
                 writer.WriteLine()
                 container.OnUpdateFile("CompileAfter", "File4", "CompileBefore", "File4")),
            false)

    [<Test>]
    member x.``Update 09 - Change item types, no project reload``() =
        x.DoContainerModificationTest(
            [ createItem "Compile" "File1"
              createItem "Resource" "File2" ],
            fun container writer ->
                 container.OnUpdateFile("Compile", "File1", "Resource", "File1")
                 writer.WriteLine()
                 container.OnUpdateFile("Resource", "File2", "Compile", "File2"))

    [<Test>]
    member x.``Update 10 - Change linked item type``() =
        x.DoContainerModificationTest(
            [ createItem "Compile" "..\\ExternalFolder\\File1" |> link "File1" ],
            fun container _ ->
                let (UnixSeparators path) = VirtualFileSystemPath.Parse("..\\ExternalFolder\\File1", InteractionContext.SolutionContext)
                container.OnUpdateFile("Compile", path, "Resource", path))

    [<Test>]
    member x.``None item duplicates``() =
        x.DoContainerInitializationTest
            [ createItem "Compile" "File1"
              createItem "None" "host.json"
              createItem "None" "host.json" ]

    [<Test>]
    member x.``Other item type duplicates``() =
        let items =
            [ createItem "AvaloniaXaml"     "App.axaml" |> imported |> wildcard
              createItem "AvaloniaXaml"     "Views[1]/MainWindow.axaml" |> imported |> wildcard
              createItem "Folder"           "Models[1]"
              createItem "AvaloniaResource" "Assets[1]/logo.ico" |> wildcard
              createItem "Compile"          "ViewModels[1]/ViewModelBase.fs"
              createItem "Compile"          "Views[1]/MainWindow.axaml.fs"
              createItem "Compile"          "Program.fs"
              createItem "AdditionalFiles"  "App.axaml" |> evaluated
              createItem "AdditionalFiles"  "Views[1]/MainWindow.axaml" |> evaluated ]
        let availableItemName = createItem "AvailableItemName" "AvaloniaXaml" |> imported
        x.DoContainerInitializationTest([[], availableItemName :: items], items)

    [<Test>]
    member x.``Folder item for a folder with items``() =
        x.DoContainerInitializationTest
            [ createItem "None"    "snapshots[1]/Test1.verified.txt" |> imported |> wildcard
              createItem "None"    "snapshots[1]/Test2.verified.txt" |> imported |> wildcard
              createItem "Compile" "Verifier.fs"
              createItem "Compile" "Program.fs"
              createItem "Folder"  "snapshots[1]" ]

    [<Test>]
    member x.``Explicit item after sources``() =
        x.DoContainerInitializationTest
            [ createItem "Compile" "Views[1]/MainWindow.fs"
              createItem "Compile" "Program.fs"
              createItem "None"    "Views[2]/Notes.txt" ]

    [<Test>]
    member x.``Modification 02 - Move None file``() =
        x.DoContainerModificationTest(
            [ createItem "Compile" "Program.fs"
              createItem "None"    "Scripts[1]/Build.fsx"
              createItem "None"    "Scripts[1]/Deploy.fsx" ],
            fun container writer ->
                writer.WriteLine("Move 'Scripts/Deploy.fsx' before 'Scripts/Build.fsx':")
                container.OnRemoveFile("None", "Scripts/Deploy.fsx")
                container.OnAddFile("None", "Scripts/Deploy.fsx", "Scripts/Build.fsx", Some RelativeToType.Before))

    [<Test>]
    member x.``Create modification context 07 - Implicit relative item``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "None"    "Notes.txt" |> imported |> wildcard
              createItem "Compile" "File2"
              createItem "None"    "Readme.md" ])

    [<Test>]
    member x.``New item context 06 - Implicit last item in folder``() =
        x.DoCreateNewItemContextTest(
            [ createItem "Compile" "File1"
              createItem "None"    "Folder[1]/Notes.txt" |> imported |> wildcard ])

    [<Test>]
    member x.``Explicit item between sources``() =
        x.DoContainerInitializationTest
            [ createItem "Compile" "Views[1]/MainWindow.fs"
              createItem "None"    "Views[1]/Notes.txt"
              createItem "Compile" "Program.fs" ]

    [<Test>]
    member x.``Wildcard item from the project file``() =
        x.DoContainerInitializationTest
            [ createItem "Compile" "Views[1]/MainWindow.fs"
              createItem "Compile" "Program.fs"
              createItem "None"    "Views[1]/Notes.txt" |> wildcard ]

    [<Test>]
    member x.``Implicit items in nested folder before sources``() =
        x.DoContainerInitializationTest
            [ createItem "None"    "Views[1]/Sub[1]/Notes.txt" |> imported |> wildcard
              createItem "None"    "Views[1]/Readme.md" |> imported |> wildcard
              createItem "Compile" "Views[1]/Sub[1]/File1.fs"
              createItem "Compile" "Views[1]/File2.fs"
              createItem "Compile" "Program.fs" ]

    [<Test>]
    member x.``Implicit items in a split folder``() =
        x.DoContainerInitializationTest
            [ createItem "None"    "Views[1]/Notes1.txt" |> imported |> wildcard
              createItem "Compile" "Views[1]/File1.fs"
              createItem "None"    "Views[1]/Notes2.txt" |> imported |> wildcard
              createItem "Compile" "Program.fs"
              createItem "Compile" "Views[2]/File2.fs"
              createItem "None"    "Views[2]/Notes3.txt" |> imported |> wildcard ]

    [<Test>]
    member x.``Modification 03 - Add source file next to implicit item``() =
        x.DoContainerModificationTest(
            [ createItem "None"    "Views[1]/MainWindow.axaml" |> imported |> wildcard
              createItem "Compile" "Views[1]/MainWindow.axaml.fs"
              createItem "Compile" "Program.fs" ],
            fun container _ ->
                container.OnAddFile("Compile", "Views/New.fs", "Program.fs", Some RelativeToType.Before))

    [<Test>]
    member x.``Modification 04 - Add None file next to source file``() =
        x.DoContainerModificationTest(
            [ createItem "Compile" "Views[1]/MainWindow.fs"
              createItem "Compile" "Program.fs" ],
            fun container _ ->
                container.OnAddFile("None", "Views/Notes.txt", "Views/MainWindow.fs", Some RelativeToType.After))

    [<Test>]
    member x.``Create modification context 08 - Wildcard relative item from the project file``() =
        x.DoCreateModificationContextTest(
            [ createItem "Compile" "File1"
              createItem "None"    "Notes.txt" |> wildcard
              createItem "Compile" "File2" ])

    [<Test>]
    member x.``Multi-target None items``() =
        let items =
            [ createItem "Compile" "Program.fs"
              createItem "None"    "TestResults[1]/NewFile.txt" ]
        x.DoContainerInitializationTest(
            [ targetFramework ".NETCoreApp" "v3.0", items
              targetFramework ".NETFramework" "v4.6.1", items ],
            items)

    member x.DoCreateModificationContextTest(items: AnItem list) =
        let relativeToTypes = [ RelativeToType.Before; RelativeToType.After ]
        x.ExecuteWithGold(fun writer ->
            let container = createContainer items writer
            let provider = FSharpItemModificationContextProvider(container)
            container.Dump(writer)
            writer.WriteLine()

            let itemsByPath =
                items |> List.map (fun item ->
                    // todo: linked
                    let path = VirtualFileSystemPath.Parse(removeIdentities item.EvaluatedInclude, InteractionContext.SolutionContext)
                    path.MakeAbsoluteBasedOn(projectDirectory), item)
                |> dict

            let viewItems = HashSet(Seq.collect (Dictionary() |> createViewItems) items)
            let viewFiles = viewItems |> Seq.filter (function | FSharpViewFile _ -> true | _ -> false) |> List.ofSeq
            for viewFile in viewFiles do
                for relativeViewItem in viewItems do
                    for relativeToType in relativeToTypes do
                        let projectItem = viewFile.ProjectItem
                        let relative = relativeViewItem.ProjectItem
                        let item = itemsByPath.TryGetValue(projectItem.Location)
                        let relativeItem = itemsByPath.TryGetValue(relative.Location)

                        let context = provider.CreateModificationContext(Some viewFile, relativeViewItem, relativeToType)
                        match relativeViewItem, context with
                        | FSharpViewFile _, Some context when
                                projectItem <> relative && isNotNull item.ItemType &&
                                equalsIgnoreCase item.ItemType relativeItem.ItemType && relativeItem.IsExplicit ->

                            let contextRelativeTo = context.RelativeTo.NotNull()
                            Assertion.Assert(eq relative.Location contextRelativeTo.ReferenceItem.Location,
                                sprintf "%O <> %O" relative contextRelativeTo.ReferenceItem.Location)

                            Assertion.Assert(eq relativeToType contextRelativeTo.Type,
                                sprintf "%O <> %O, %O, %O " relativeToType contextRelativeTo.Type
                                        relative.Location contextRelativeTo.ReferenceItem.Location)
                        | _ ->
                            let (NormalizedPath path) = viewFile.Location
                            writer.Write(path)
                            writer.Write(sprintf " %O %O -> " relativeToType relativeViewItem)
                            writer.WriteLine(
                                match context with
                                | Some context ->
                                    let (NormalizedPath path) = context.RelativeTo.NotNull().ReferenceItem.Location
                                    sprintf "%O %s" context.RelativeTo.Type path
                                | _ -> "null")
                writer.WriteLine()) |> ignore

    member x.DoCreateNewItemContextTest(items: AnItem list, ?emptyFolders: string list, ?setup: LoggingFSharpItemsContainer -> unit) =
        x.ExecuteWithGold(fun writer ->
            let container = createContainer items writer
            (defaultArg setup ignore) container
            let provider = FSharpItemModificationContextProvider(container)
            container.Dump(writer)
            writer.WriteLine()

            let solutionItems = Dictionary()
            let project = getOrCreateFolder projectDirectory solutionItems
            let viewItems =
                Seq.append
                    (items |> Seq.collect (createViewItems solutionItems))
                    (defaultArg emptyFolders [] |> Seq.map (fun path -> createViewFolder (projectPath path) 1 solutionItems))
                |> Seq.distinct
                |> List.ofSeq

            let relativeItems = ("Project", box project) :: [ for viewItem in viewItems -> string viewItem, box viewItem ]
            for name, relativeItem in relativeItems do
                let context = provider.CreateModificationContext(None, relativeItem, RelativeToType.Inside)
                writer.WriteLine(
                    match context with
                    | Some context ->
                        let (NormalizedPath path) = context.RelativeTo.NotNull().ReferenceItem.Location
                        sprintf "%s -> %O %s" name context.RelativeTo.Type path
                    | _ -> sprintf "%s -> null" name)) |> ignore


    member x.DoAddFileRelativeBeforeTest(items: string list, filePath, relativeBefore) =
        x.DoAddFileRelativeToTests(items, filePath, relativeBefore, null)

    member x.DoAddFileRelativeAfterTest(items: string list, filePath, relativeAfter) =
        x.DoAddFileRelativeToTests(items, filePath, null, relativeAfter)

    member x.DoAddFileRelativeToTests(items: string list, filePath, relativeBefore, relativeAfter) =
        x.ExecuteWithGold(fun writer ->
            let mutable addBeforeDump: string = null
            let mutable addAfterDump: string = null

            if isNotNull relativeBefore then
              addBeforeDump <- x.DoAddFileImpl(items, filePath, relativeBefore, RelativeToType.Before, writer, true)

            if isNotNull relativeAfter then
              addAfterDump <- x.DoAddFileImpl(items, filePath, relativeAfter, RelativeToType.After, writer, isNull relativeBefore )

            if (isNotNull addBeforeDump && isNotNull addAfterDump) then
              writer.WriteLine(sprintf "Dumps are equal: %O" (addBeforeDump.Equals(addAfterDump, StringComparison.Ordinal))))
        |> ignore

    member x.DoAddFileImpl(items, filePath, relativeTo, relativeToType, writer: TextWriter, shouldDumpInitial) =
        let container = createContainer (items |> List.map (createItem "Compile")) writer
        if shouldDumpInitial then
            container.Dump(writer)
            writer.WriteLine()

        writer.WriteLine("=======")
        container.OnAddFile("Compile", filePath, relativeTo, Some relativeToType)

        let stringWriter = new StringWriter()
        container.Dump(stringWriter)
        writer.WriteLine()
        writer.WriteLine(stringWriter.ToString())

        stringWriter.ToString()

    // Dumps IFSharpItemsContainer.GetFolderItems for the folder at queryPath (identity defaults to
    // 1), so we can pin down exactly which items a folder move expands to. `setup` can add empty
    // folders (they can't be declared in the initial item list, which only holds Compile items).
    member x.DoGetFolderItemsTest(items: string list, queryPath: string, ?identity: int, ?setup: LoggingFSharpItemsContainer -> unit) =
        let identity = defaultArg identity 1
        x.ExecuteWithGold(fun writer ->
            let container = createContainer (items |> List.map (createItem "Compile")) writer
            (defaultArg setup ignore) container
            container.Dump(writer)
            writer.WriteLine()
            writer.WriteLine("=======")
            writer.WriteLine(sprintf "GetFolderItems('%s'[%d]):" queryPath identity)
            let viewFolder = createViewFolder (projectPath queryPath) identity (Dictionary())
            for path in (container :> IFSharpItemsContainer).GetFolderItems(viewFolder) do
                let (NormalizedPath rel) = path
                writer.WriteLine(rel))
        |> ignore

    member x.DoContainerModificationTest(items: string list, action: LoggingFSharpItemsContainer -> TextWriter -> unit, ?dump) =
        x.DoContainerModificationTest(items |> List.map (createItem "Compile"), action, ?dump = dump)

    member x.DoContainerModificationTests(items: string list, actions: (LoggingFSharpItemsContainer -> TextWriter -> unit) list, ?dump) =
        x.DoContainerModificationTests(items |> List.map (createItem "Compile"), actions, ?dump = dump)

    member x.DoContainerModificationTest(items: AnItem list, action: LoggingFSharpItemsContainer -> TextWriter -> unit, ?dump) =
        x.DoContainerModificationTests(items, [action], ?dump = dump)

    member x.DoContainerModificationTests(items: AnItem list, actions: (LoggingFSharpItemsContainer -> TextWriter -> unit) list, ?dump) =
        let dump = defaultArg dump true
        x.ExecuteWithGold(fun writer ->
            let container = createContainer items writer
            container.Dump(writer)

            writer.WriteLine()
            writer.WriteLine("=======")

            for action in actions do
                action container writer
                writer.WriteLine()
                if dump then
                    container.Dump(writer)
                    writer.WriteLine()) |> ignore

    member x.DoContainerInitializationTest(items: AnItem list) =
        x.DoContainerInitializationTest([[], items], items)

    member x.DoContainerInitializationTest(parts: (RdProjectProperty list * AnItem list) list, items: AnItem list) =
        x.ExecuteWithGold(fun writer ->
            let container = createContainerWithParts parts writer
            let solutionItems = Dictionary()

            writer.WriteLine()
            writer.WriteLine("=== Container Dump ===")
            container.Dump(writer)

            let dumpStructure items solutionItems =
                writer.WriteLine()
                writer.WriteLine("=== Structure API ===")

                for item in items do
                    let mutable identString = ""
                    let ident () =
                        identString <- identString + "  "

                    for viewItem in createViewItems solutionItems item do
                        let name = viewItem.ProjectItem.Name
                        let sortKey =
                            match container.TryGetSortKey(viewItem) with
                            | Some sortKey -> sortKey.ToString()
                            | None -> "null"
                        writer.Write $"%s{identString}%s{name} SortKey={sortKey}"
                        match viewItem with
                        | FSharpViewFolder _ ->
                            writer.WriteLine()
                            ident ()
                        | FSharpViewFile _ ->
                            container.TryGetParentFolderIdentity(viewItem)
                            |> sprintf " ParentFolderIdentity=%O"
                            |> writer.WriteLine

            let dumpParentFolders items solutionItems =
                writer.WriteLine()
                writer.WriteLine("=== Parent Folders API ===")

                let emptyFolders =
                    items |> List.choose (fun item ->
                        match item.ItemType with
                        | Folder -> Some (VirtualFileSystemPath.Parse(removeIdentities item.EvaluatedInclude, InteractionContext.SolutionContext))
                        | _ -> None)

                let folders =
                    items |> Seq.collect (fun item ->
                        VirtualFileSystemPath.Parse(removeIdentities item.EvaluatedInclude, InteractionContext.SolutionContext).GetParentDirectories())
                    |> Seq.append emptyFolders
                    |> HashSet

                for path in folders.OrderBy(fun x -> x.FullPath) do
                    writer.WriteLine(path)
                    for folder, parent in container.CreateFoldersWithParents(getOrCreateFolder path solutionItems) do
                        writer.WriteLine(sprintf "  %O -> %O" folder parent)

            dumpStructure items solutionItems
            dumpParentFolders items solutionItems) |> ignore


[<Struct>]
type AnItem =
    { ItemType: string
      EvaluatedInclude: string
      Link: string
      Origin: RdProjectItemOrigin
      FromWildcard: Nullable<bool> }

    member x.IsExplicit =
        x.Origin :? RdThisProjectItemOrigin && x.FromWildcard = Nullable(false)


let itemFilterProvider =
    let defaultBuildActions =
        [| yield! MsBuildCommonBuildActionsProvider().DefaultBuildActions
           yield BuildActions.compileBefore
           yield BuildActions.compileAfter |]

    let availableItemNameProvider = AvailableItemNameElementBuildActionProvider()

    { new IItemTypeFilterProvider with
        member x.CreateItemFilter(projectPart, _) =
            let buildActions = HashSet(defaultBuildActions)
            for item in projectPart.GetAvailableItems() do
                match availableItemNameProvider.GetFromProjectItem(item) with
                | null -> ()
                | buildAction -> buildActions.Add(buildAction) |> ignore
            MsBuildItemTypeFilter(buildActions) }


type LoggingFSharpItemsContainer(writer, refresher) as this =
    inherit FSharpItemsContainer(Lifetime.Eternal, DummyLogger.Instance, DummyFSharpItemsContainerLoader.Instance, 
    refresher, itemFilterProvider, null, null)

    let container = this :> IFSharpItemsContainer

    member x.OnAddFile(itemType, location, relativeTo, relativeToType: RelativeToType option) =
        let output, relativeToPath =
            match relativeTo with
            | null -> "", null
            | relativeTo -> sprintf " %O '%O'" (relativeToType.NotNull().Value) relativeTo, projectPath relativeTo
        writer.Write(sprintf "Add '%O'" location)
        writer.WriteLine(output)
        let path = projectPath location
        container.OnAddFile(projectMark, itemType, path, path, EmptyDictionary.Instance, relativeToPath, Option.toNullable relativeToType)

    member x.OnRemoveFile(itemType, location) =
        writer.WriteLine(sprintf "Remove '%O'" location)
        container.OnRemoveFile(projectMark, itemType, projectPath location)

    member x.OnRemoveFolder(location) =
        writer.WriteLine(sprintf "Remove folder '%O'" location)
        container.OnRemoveFolder(projectMark, projectPath location)

    member x.OnAddFolder(location, relativeTo, relativeToType: RelativeToType option) =
        let output, relativeToPath =
            match relativeTo with
            | null -> "", null
            | relativeTo -> sprintf " %O '%O'" (relativeToType.NotNull().Value) relativeTo, projectPath relativeTo
        writer.Write(sprintf "Add folder '%O'" location)
        writer.WriteLine(output)
        container.OnAddFolder(projectMark, projectPath location, relativeToPath, Option.toNullable relativeToType)

    member x.OnUpdateFile(oldItemType, oldLocation, newItemType, newLocation) =
        writer.WriteLine(sprintf "Update file: '%O' (%O) -> '%O' (%O)" oldLocation oldItemType newLocation newItemType)
        container.OnUpdateFile(projectMark, oldItemType, projectPath oldLocation, newItemType, projectPath newLocation,
            EmptyDictionary.Instance)

    member x.OnUpdateFolder(oldLocation, newLocation) =
        writer.WriteLine(sprintf "Update folder: '%O' -> '%O'" oldLocation newLocation)
        container.OnUpdateFolder(projectMark, projectPath oldLocation, projectPath newLocation)

    member x.Dump(writer) = container.Dump(writer)
    member x.TryGetSortKey(viewItem) = container.TryGetSortKey(viewItem)
    member x.TryGetParentFolderIdentity(viewItem) = container.TryGetParentFolderIdentity(viewItem)
    member x.CreateFoldersWithParents(folder) = container.CreateFoldersWithParents(folder)

    override x.NotifyProjectLoaded _ = ()


type DummyFSharpItemsContainerLoader() =
    inherit FSharpItemsContainerLoader(Lifetime.Eternal, null, null)

    override x.GetMap() = Dictionary<IProjectMark, ProjectMapping>() :> _
    static member val Instance = DummyFSharpItemsContainerLoader()
