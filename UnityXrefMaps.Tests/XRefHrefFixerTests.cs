using System;

namespace UnityXrefMaps.Tests
{
    public class XRefHrefFixerTests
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
        public void Unity_Fix(string apiUrl, string name, string commentId, string expected)
        {
            XrefMapReference xrefMapReference = new()
            {
                Name = name,
                CommentId = commentId,
            };

            Assert.Equal(expected, XRefHrefFixer.Fix(apiUrl, xrefMapReference, ["UnityEngine"], false));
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

            Assert.Equal(expected, XRefHrefFixer.Fix(apiUrl, xrefMapReference, Array.Empty<string>(), true));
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

            string href = XRefHrefFixer.Fix("https://docs.unity3d.com/Packages/com.unity.inputsystem@1.17/api/", xrefMapReference, Array.Empty<string>(), true);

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

            Assert.Equal(apiUrl + expectedPage, XRefHrefFixer.Fix(apiUrl, xrefMapReference, Array.Empty<string>(), true));
        }
    }
}
