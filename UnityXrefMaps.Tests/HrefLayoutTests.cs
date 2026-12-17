namespace UnityXrefMaps.Tests;

public class HrefLayoutTests
{
    [Theory]
    [InlineData(
        "https://docs.unity3d.com/6000.0/Documentation/ScriptReference/",
        "UnityEngine",
        "N:UnityEngine",
        "https://docs.unity3d.com/6000.0/Documentation/ScriptReference/index.html")]
    [InlineData(
        "https://docs.unity3d.com/6000.0/Documentation/ScriptReference/",
        "GameObject",
        "T:UnityEngine.GameObject",
        "https://docs.unity3d.com/6000.0/Documentation/ScriptReference/GameObject.html")]
    [InlineData(
        "https://docs.unity3d.com/6000.0/Documentation/ScriptReference/",
        "SetHoles(int, int, bool[,])",
        "M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])",
        "https://docs.unity3d.com/6000.0/Documentation/ScriptReference/TerrainData.SetHoles.html")]
    [InlineData(
        "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/",
        "unloading",
        "E:UnityEngine.Application.unloading",
        "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Application-unloading.html")]
    [InlineData(
        "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/",
        "this[int]",
        "P:UnityEngine.Vector3.Item(System.Int32)",
        "https://docs.unity3d.com/6000.1/Documentation/ScriptReference/Vector3.Index_operator.html")]
    public void Unity_Fix(string apiUrl, string name, string commentId, string expected)
    {
        XrefMapReference xrefMapReference = new()
        {
            Name = name,
            CommentId = commentId,
        };

        Assert.Equal(expected, new DocsUnity3dHrefLayout(apiUrl, ["UnityEngine"]).Fix(xrefMapReference));
    }

    // Operator pages of the Unity 6000.6 Scripting API, each checked online (status 200) on 2026-12-05; the conversion
    // pages checked against their description on 6000.1 and 6000.4 on 2026-12-14.
    [Theory]
    [InlineData("M:UnityEngine.Vector3.op_Addition(UnityEngine.Vector3,UnityEngine.Vector3)", "Vector3-operator_add")]
    [InlineData("M:UnityEngine.Vector3.op_Subtraction(UnityEngine.Vector3,UnityEngine.Vector3)", "Vector3-operator_subtract")]
    [InlineData("M:UnityEngine.Vector3.op_UnaryNegation(UnityEngine.Vector3)", "Vector3-operator_subtract")]
    [InlineData("M:UnityEngine.Vector3.op_Multiply(UnityEngine.Vector3,System.Single)", "Vector3-operator_multiply")]
    [InlineData("M:UnityEngine.Vector3.op_Division(UnityEngine.Vector3,System.Single)", "Vector3-operator_divide")]
    [InlineData("M:UnityEngine.Vector3.op_Equality(UnityEngine.Vector3,UnityEngine.Vector3)", "Vector3-operator_eq")]
    [InlineData("M:UnityEngine.Vector3.op_Inequality(UnityEngine.Vector3,UnityEngine.Vector3)", "Vector3-operator_ne")]
    [InlineData("M:UnityEngine.EntityId.op_LessThan(UnityEngine.EntityId,UnityEngine.EntityId)", "EntityId-operator_lt")]
    [InlineData("M:UnityEngine.EntityId.op_GreaterThan(UnityEngine.EntityId,UnityEngine.EntityId)", "EntityId-operator_gt")]
    [InlineData("M:UnityEngine.EntityId.op_LessThanOrEqual(UnityEngine.EntityId,UnityEngine.EntityId)", "EntityId-operator_lte")]
    [InlineData("M:UnityEngine.EntityId.op_GreaterThanOrEqual(UnityEngine.EntityId,UnityEngine.EntityId)", "EntityId-operator_gte")]
    [InlineData("M:Unity.IntegerTime.DiscreteTime.op_Modulus(Unity.IntegerTime.DiscreteTime,Unity.IntegerTime.DiscreteTime)", "Unity.IntegerTime.DiscreteTime-operator_Modulus")]
    [InlineData("M:Unity.U2D.Physics.PhysicsMask.op_BitwiseAnd(Unity.U2D.Physics.PhysicsMask,Unity.U2D.Physics.PhysicsMask)", "Unity.U2D.Physics.PhysicsMask-operator_BitwiseAnd")]
    [InlineData("M:Unity.U2D.Physics.PhysicsMask.op_LeftShift(Unity.U2D.Physics.PhysicsMask,System.Int32)", "Unity.U2D.Physics.PhysicsMask-operator_LeftShift")]
    [InlineData("M:Unity.U2D.Physics.PhysicsMask.op_OnesComplement(Unity.U2D.Physics.PhysicsMask)", "Unity.U2D.Physics.PhysicsMask-operator_OnesComplement")]
    // A conversion page is named after the source type of an implicit operator, the target type of an explicit one.
    [InlineData("M:UnityEngine.Color.op_Implicit(UnityEngine.Color)~UnityEngine.Vector4", "Color-operator_Color")]
    [InlineData("M:UnityEngine.Color.op_Implicit(UnityEngine.Vector4)~UnityEngine.Color", "Color-operator_Vector4")]
    [InlineData("M:UnityEngine.Vector2.op_Implicit(UnityEngine.Vector2)~UnityEngine.Vector3", "Vector2-operator_Vector2")]
    [InlineData("M:UnityEngine.LayerMask.op_Implicit(System.Int32)~UnityEngine.LayerMask", "LayerMask-operator_int")]
    [InlineData("M:UnityEngine.RenderingLayerMask.op_Implicit(System.UInt32)~UnityEngine.RenderingLayerMask", "RenderingLayerMask-operator_uint")]
    [InlineData("M:UnityEngine.Object.op_Implicit(UnityEngine.Object)~System.Boolean", "Object-operator_Object")]
    [InlineData("M:UnityEngine.UIElements.BindingId.op_Implicit(UnityEngine.UIElements.BindingId@)~System.String", "UIElements.BindingId-operator_BindingId")]
    [InlineData("M:Unity.Collections.NativeSlice`1.op_Implicit(Unity.Collections.NativeArray{`0})~Unity.Collections.NativeSlice{`0}", "Unity.Collections.NativeSlice_1-operator_NativeArrayT")]
    [InlineData("M:Unity.U2D.Physics.PhysicsFixedJoint.op_Implicit(Unity.U2D.Physics.PhysicsFixedJoint)~Unity.U2D.Physics.PhysicsJoint", "Unity.U2D.Physics.PhysicsFixedJoint-operator_PhysicsFixedJoint")]
    [InlineData("M:Unity.ProjectAuditor.Editor.Core.SerializableEnum`1.op_Implicit(Unity.ProjectAuditor.Editor.Core.SerializableEnum{`0})~`0", "Unity.ProjectAuditor.Editor.Core.SerializableEnum_1-operator_SerializableEnumT")]
    [InlineData("M:Unity.ProjectAuditor.Editor.Core.SerializableEnum`1.op_Implicit(`0)~Unity.ProjectAuditor.Editor.Core.SerializableEnum{`0}", "Unity.ProjectAuditor.Editor.Core.SerializableEnum_1-operator_T")]
    [InlineData("M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", "Vector2Int-operator_Vector3Int")]
    [InlineData("M:UnityEngine.Rendering.ShaderTagId.op_Explicit(UnityEngine.Rendering.ShaderTagId)~System.String", "Rendering.ShaderTagId-operator_string")]
    [InlineData("M:UnityEditor.Media.MediaTime.op_Explicit(UnityEditor.Media.MediaTime)~System.Double", "Media.MediaTime-operator_double")]
    public void Unity_Fix_Operator(string commentId, string expectedPage)
    {
        const string apiUrl = "https://docs.unity3d.com/6000.6/Documentation/ScriptReference/";

        XrefMapReference xrefMapReference = new()
        {
            Name = "operator",
            CommentId = commentId,
        };

        Assert.Equal($"{apiUrl}{expectedPage}.html", new DocsUnity3dHrefLayout(apiUrl, ["UnityEditor", "UnityEngine"]).Fix(xrefMapReference));
    }

    // Up to 2022.1, 2021.3 excepted, an explicit conversion page is `operator_` alone; each page checked online (status
    // 200, and 404 for the other name) on 2026-12-17. Implicit conversions keep their name.
    [Theory]
    [InlineData("2018.3", "M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", "Vector2Int-operator_")]
    [InlineData("2021.2", "M:UnityEngine.Vector3Int.op_Explicit(UnityEngine.Vector3Int)~UnityEngine.Vector2Int", "Vector3Int-operator_")]
    [InlineData("2022.1", "M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", "Vector2Int-operator_")]
    [InlineData("2021.3", "M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", "Vector2Int-operator_Vector3Int")]
    [InlineData("2022.2", "M:UnityEngine.Vector3Int.op_Explicit(UnityEngine.Vector3Int)~UnityEngine.Vector2Int", "Vector3Int-operator_Vector2Int")]
    [InlineData(null, "M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", "Vector2Int-operator_Vector3Int")]
    [InlineData("2020.3", "M:UnityEngine.Vector2.op_Implicit(UnityEngine.Vector2)~UnityEngine.Vector3", "Vector2-operator_Vector2")]
    public void Unity_Fix_ExplicitConversion_DependsOnVersion(string? shortVersion, string commentId, string expectedPage)
    {
        string apiUrl = $"https://docs.unity3d.com/{shortVersion ?? "6000.1"}/Documentation/ScriptReference/";

        XrefMapReference xrefMapReference = new()
        {
            Name = "operator",
            CommentId = commentId,
        };

        Assert.Equal($"{apiUrl}{expectedPage}.html", new DocsUnity3dHrefLayout(apiUrl, ["UnityEngine"], shortVersion).Fix(xrefMapReference));
    }

    // Conversion types whose generic arguments must be removed from the page name, nested ones included.
    [Theory]
    [InlineData("M:Namespace.Type.op_Implicit(System.Span{System.Collections.Generic.List{System.Int32}})~Namespace.Type", "Namespace.Type-operator_SpanT")]
    [InlineData("M:Namespace.Type.op_Explicit(Namespace.Type)~System.Span{System.Collections.Generic.List{System.Int32}}", "Namespace.Type-operator_SpanT")]
    [InlineData("M:Namespace.Type.op_Explicit(Namespace.Type)~Namespace.Outer{System.Int32}.Inner", "Namespace.Type-operator_Inner")]
    public void Unity_Fix_ConversionToGenericType_RemovesGenericArguments(string commentId, string expectedPage)
    {
        const string apiUrl = "https://docs.unity3d.com/6000.6/Documentation/ScriptReference/";

        XrefMapReference xrefMapReference = new()
        {
            Name = "operator",
            CommentId = commentId,
        };

        Assert.Equal($"{apiUrl}{expectedPage}.html", new DocsUnity3dHrefLayout(apiUrl, []).Fix(xrefMapReference));
    }

    // Pages of the Unity 6000.3 Scripting API on docs.unity.com, one per kind of entry, each checked online (status 200)
    // on 2026-12-13.
    [Theory]
    [InlineData("N:UnityEngine.UIElements", "unityengine/uielements")]
    [InlineData("T:UnityEngine.GameObject", "unityengine/gameobject")]
    [InlineData("T:UnityEditor.Handles.DrawingScope", "unityeditor/handles/drawingscope")]
    [InlineData("T:UnityEditor.Search.QueryEngine`1", "unityeditor/search/queryengine1")]
    [InlineData("M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])", "unityengine/terraindata/setholes")]
    [InlineData("M:Unity.Collections.NativeArray`1.ReadOnly.CopyTo(Unity.Collections.NativeArray{`0})", "unity/collections/nativearray1/readonly/copyto")]
    [InlineData("M:Unity.Collections.LowLevel.Unsafe.UnsafeUtility.As``2(``0@)", "unity/collections/lowlevel/unsafe/unsafeutility/as")]
    [InlineData("M:UnityEngine.Color32.#ctor(System.Byte,System.Byte,System.Byte,System.Byte)", "unityengine/color32/ctor")]
    [InlineData("M:UnityEngine.UIElements.TransitionEventBase`1.#ctor", "unityengine/uielements/transitioneventbase1/ctor")]
    [InlineData("M:UnityEngine.Vector3.op_Equality(UnityEngine.Vector3,UnityEngine.Vector3)", "unityengine/vector3/op-equality")]
    [InlineData("M:UnityEngine.Vector3.op_Inequality(UnityEngine.Vector3,UnityEngine.Vector3)", "unityengine/vector3/op-inequality")]
    [InlineData("M:UnityEngine.Vector3.op_UnaryNegation(UnityEngine.Vector3)", "unityengine/vector3/op-unarynegation")]
    [InlineData("M:Unity.IntegerTime.DiscreteTime.op_Modulus(Unity.IntegerTime.DiscreteTime,Unity.IntegerTime.DiscreteTime)", "unity/integertime/discretetime/op-modulus")]
    [InlineData("M:UnityEngine.Vector2.op_Implicit(UnityEngine.Vector2)~UnityEngine.Vector3", "unityengine/vector2/op-implicit")]
    [InlineData("M:UnityEngine.Vector2Int.op_Explicit(UnityEngine.Vector2Int)~UnityEngine.Vector3Int", "unityengine/vector2int/op-explicit")]
    [InlineData("P:UnityEngine.Rendering.RasterState.offsetUnits", "unityengine/rendering/rasterstate/offsetunits")]
    [InlineData("P:UnityEngine.Vector2.Item(System.Int32)", "unityengine/vector2/item")]
    [InlineData("F:UnityEngine.Experimental.Rendering.GraphicsFormat.RGBA_DXT5_SRGB", "unityengine/experimental/rendering/graphicsformat/rgba-dxt5-srgb")]
    [InlineData("E:UnityEditor.Lightmapping.started", "unityeditor/lightmapping/started")]
    public void Unity_Fix_DocsUnityCom(string commentId, string expectedPage)
    {
        const string apiUrl = "https://docs.unity.com/en-us/engine/6000.3/script-reference/";

        XrefMapReference xrefMapReference = new()
        {
            Name = "name",
            CommentId = commentId,
        };

        // docs.unity.com keeps every namespace in its paths: the namespaces to trim are ignored.
        Assert.Equal(apiUrl + expectedPage, new DocsUnityComHrefLayout(apiUrl, s_namespaces).Fix(xrefMapReference));
    }

    // The namespaces of the docs.unity.com cases, as the N: references of a map give them.
    private static readonly HashSet<string> s_namespaces =
    [
        "Unity.Collections", "Unity.Collections.LowLevel.Unsafe", "Unity.IntegerTime", "UnityEditor", "UnityEditor.Search",
        "UnityEngine", "UnityEngine.Experimental.Rendering", "UnityEngine.LowLevelPhysics2D", "UnityEngine.Rendering",
        "UnityEngine.UIElements",
    ];

    // Types nested twice or more, each checked online (status 200) on 2026-12-13: docs.unity.com keeps the outermost type
    // as its own path segment and joins the names of the nested types into the next one.
    [Theory]
    [InlineData("T:UnityEngine.LowLevelPhysics2D.PhysicsQuery.TimeOfImpactResult.State", "unityengine/lowlevelphysics2d/physicsquery/timeofimpactresultstate")]
    [InlineData("F:UnityEngine.LowLevelPhysics2D.PhysicsShape.SurfaceMaterial.MixingMode.Mean", "unityengine/lowlevelphysics2d/physicsshape/surfacematerialmixingmode/mean")]
    [InlineData("M:UnityEditor.TypeCache.MethodCollection.Enumerator.Dispose", "unityeditor/typecache/methodcollectionenumerator/dispose")]
    public void Unity_Fix_DocsUnityCom_NestedTwice_JoinsNestedTypeNames(string commentId, string expectedPage)
    {
        const string apiUrl = "https://docs.unity.com/en-us/engine/6000.3/script-reference/";

        XrefMapReference xrefMapReference = new()
        {
            Name = "name",
            CommentId = commentId,
        };

        Assert.Equal(apiUrl + expectedPage, new DocsUnityComHrefLayout(apiUrl, s_namespaces).Fix(xrefMapReference));
    }

    [Theory]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "UnityEngine.InputSystem",
        "N:UnityEngine.InputSystem",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.html")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "InputSystem",
        "T:UnityEngine.InputSystem.InputSystem",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputSystem.html")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "Enable()",
        "M:UnityEngine.InputSystem.InputActionAsset.Enable",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_Enable")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "Contains(InputAction)",
        "M:UnityEngine.InputSystem.InputActionAsset.Contains(UnityEngine.InputSystem.InputAction)",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_Contains_UnityEngine_InputSystem_InputAction_")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "FindBinding(InputBinding, out InputAction)",
        "M:UnityEngine.InputSystem.InputActionAsset.FindBinding(UnityEngine.InputSystem.InputBinding,UnityEngine.InputSystem.InputAction@)",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_FindBinding_UnityEngine_InputSystem_InputBinding_UnityEngine_InputSystem_InputAction__")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "AddDevice<TDevice>(string)",
        "M:UnityEngine.InputSystem.InputSystem.AddDevice``1(System.String)",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputSystem.html#UnityEngine_InputSystem_InputSystem_AddDevice__1_System_String_")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "remoting",
        "P:UnityEngine.InputSystem.InputSystem.remoting",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputSystem.html#UnityEngine_InputSystem_InputSystem_remoting")]
    [InlineData(
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/",
        "SetHoles(int, int, bool[,])",
        "M:UnityEngine.TerrainData.SetHoles(System.Int32,System.Int32,System.Boolean[0:,0:])",
        "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.TerrainData.html#UnityEngine_TerrainData_SetHoles_System_Int32_System_Int32_System_Boolean_0__0___")]
    public void Package_Fix(string apiUrl, string name, string commentId, string expected)
    {
        XrefMapReference xrefMapReference = new()
        {
            Name = name,
            CommentId = commentId,
        };

        Assert.Equal(expected, new PackageHrefLayout(apiUrl).Fix(xrefMapReference));
    }

    [Theory]
    [InlineData("Enable", "M:UnityEngine.InputSystem.InputActionAsset.Enable", "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_Enable")]
    [InlineData("Enable()", "M:UnityEngine.InputSystem.InputActionAsset.Disable", "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_Disable")]
    [InlineData("Contains(InputAction)", "M:UnityEngine.InputSystem.InputActionAsset.Find(UnityEngine.InputSystem.InputAction)", "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_Find_UnityEngine_InputSystem_InputAction_")]
    [InlineData("remoting", "P:UnityEngine.InputSystem.InputSystem.settings", "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputSystem.html#UnityEngine_InputSystem_InputSystem_settings")]
    [InlineData("remoting", "F:UnityEngine.InputSystem.InputSystem.settings", "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/UnityEngine.InputSystem.InputSystem.html#UnityEngine_InputSystem_InputSystem_settings")]
    public void Package_Fix_NameNotInUid_FallsBackToDeclaringType(string name, string commentId, string expected)
    {
        XrefMapReference xrefMapReference = new()
        {
            Name = name,
            CommentId = commentId,
        };

        string? href = new PackageHrefLayout("https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/").Fix(xrefMapReference);

        Assert.Equal(expected, href);
    }

    // Real references from a DocFX xref map of com.unity.inputsystem whose name differs from their uid (constructors,
    // indexers, operators, finalizers). The expected hrefs are the ones DocFX generated for them.
    [Theory]
    [InlineData("InputAction()", "M:UnityEngine.InputSystem.InputAction.#ctor", "UnityEngine.InputSystem.InputAction.html#UnityEngine_InputSystem_InputAction__ctor")]
    [InlineData("InputActionMap(string)", "M:UnityEngine.InputSystem.InputActionMap.#ctor(System.String)", "UnityEngine.InputSystem.InputActionMap.html#UnityEngine_InputSystem_InputActionMap__ctor_System_String_")]
    [InlineData("this[string]", "P:UnityEngine.InputSystem.InputActionAsset.Item(System.String)", "UnityEngine.InputSystem.InputActionAsset.html#UnityEngine_InputSystem_InputActionAsset_Item_System_String_")]
    [InlineData("this[string]", "P:UnityEngine.InputSystem.InputActionMap.Item(System.String)", "UnityEngine.InputSystem.InputActionMap.html#UnityEngine_InputSystem_InputActionMap_Item_System_String_")]
    [InlineData("operator ==(InputActionProperty, InputActionProperty)", "M:UnityEngine.InputSystem.InputActionProperty.op_Equality(UnityEngine.InputSystem.InputActionProperty,UnityEngine.InputSystem.InputActionProperty)", "UnityEngine.InputSystem.InputActionProperty.html#UnityEngine_InputSystem_InputActionProperty_op_Equality_UnityEngine_InputSystem_InputActionProperty_UnityEngine_InputSystem_InputActionProperty_")]
    [InlineData("operator !=(InputActionProperty, InputActionProperty)", "M:UnityEngine.InputSystem.InputActionProperty.op_Inequality(UnityEngine.InputSystem.InputActionProperty,UnityEngine.InputSystem.InputActionProperty)", "UnityEngine.InputSystem.InputActionProperty.html#UnityEngine_InputSystem_InputActionProperty_op_Inequality_UnityEngine_InputSystem_InputActionProperty_UnityEngine_InputSystem_InputActionProperty_")]
    [InlineData("~RebindingOperation()", "M:UnityEngine.InputSystem.InputActionRebindingExtensions.RebindingOperation.Finalize", "UnityEngine.InputSystem.InputActionRebindingExtensions.RebindingOperation.html#UnityEngine_InputSystem_InputActionRebindingExtensions_RebindingOperation_Finalize")]
    [InlineData("implicit operator InputAction(InputActionReference)", "M:UnityEngine.InputSystem.InputActionReference.op_Implicit(UnityEngine.InputSystem.InputActionReference)~UnityEngine.InputSystem.InputAction", "UnityEngine.InputSystem.InputActionReference.html#UnityEngine_InputSystem_InputActionReference_op_Implicit_UnityEngine_InputSystem_InputActionReference__UnityEngine_InputSystem_InputAction")]
    public void Package_Fix_RealNameNotInUid_MatchesDocFxHref(string name, string commentId, string expectedPage)
    {
        const string apiUrl = "https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/api/";

        XrefMapReference xrefMapReference = new()
        {
            Name = name,
            CommentId = commentId,
        };

        Assert.Equal(apiUrl + expectedPage, new PackageHrefLayout(apiUrl).Fix(xrefMapReference));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("UnityEngine.GameObject")]
    public void Fix_NoTypeAndUidCommentId_ReturnsNull(string? commentId)
    {
        XrefMapReference xrefMapReference = new() { CommentId = commentId };

        Assert.Null(new DocsUnity3dHrefLayout("https://docs.unity3d.com/6000.0/Documentation/ScriptReference/", []).Fix(xrefMapReference));
    }

    [Theory]
    [InlineData("https://docs.unity3d.com/6000.0/Documentation/ScriptReference/", false, nameof(DocsUnity3dHrefLayout))]
    [InlineData("https://DOCS.UNITY.COM/en-us/engine/6000.3/script-reference/", false, nameof(DocsUnityComHrefLayout))]
    [InlineData("https://docs.unity.com/en-us/engine/6000.3/script-reference/", true, nameof(PackageHrefLayout))]
    [InlineData("not a url", false, nameof(DocsUnity3dHrefLayout))]
    public void Create_PicksPackageThenHost(string apiUrl, bool isPackage, string expected)
    {
        // A type name: the layouts are internal, a public test method cannot take their type.
        Assert.Equal(expected, HrefLayout.Create(apiUrl, isPackage, [], new HashSet<string>(), shortVersion: null).GetType().Name);
    }
}
