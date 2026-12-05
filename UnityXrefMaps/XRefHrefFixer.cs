using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace UnityXrefMaps
{
    internal static partial class XRefHrefFixer
    {
        public static string Fix(string apiUrl, XrefMapReference xrefMapReference, IEnumerable<string> hrefNamespacesToTrim, bool isPackage)
        {
            // A comment id is `<type>:<uid>`; the uid can hold colons, e.g. multidimensional array bounds `[0:,0:]`.
            string[] parts = xrefMapReference.CommentId!.Split(':', 2);
            string type = parts[0];
            string uid = parts[1];

            if (isPackage)
            {
                return FixPackage(apiUrl, type, uid);
            }
            else
            {
                return FixUnity(apiUrl, type, uid, hrefNamespacesToTrim);
            }
        }

        /// <summary>
        /// Returns the href of a package API entry, following the URL layout DocFX uses for the package API sites.
        /// </summary>
        /// <param name="apiUrl">The root URL of the package API, e.g. <c>https://docs.unity3d.com/Packages/com.unity.inputsystem@1.11/api/</c>.</param>
        /// <param name="type">The kind of entry: the comment id prefix (<c>N</c>, <c>T</c>, <c>M</c>, <c>P</c>, <c>F</c>, <c>E</c>, <c>Overload</c>).</param>
        /// <param name="uid">The uid of the entry, without the comment id prefix.</param>
        /// <returns>
        /// A namespace or a type: its own page (<c>{apiUrl}{uid}.html</c>). Any member: the page of its declaring type,
        /// with an anchor made of its uid where every non-word character becomes <c>_</c>.
        /// </returns>
        /// <seealso href="https://docs.unity3d.com/Packages/com.unity.package-manager-doctools@3.14/manual/index.html"/>
        /// <seealso href="https://github.com/dotnet/docfx/blob/main/src/Docfx.Dotnet/SymbolUrlResolver.cs#L37"/>
        private static string FixPackage(string apiUrl, string type, string uid)
        {
            if (type is "N" or "T")
            {
                return $"{apiUrl}{uid}.html";
            }

            string anchor = NonWordCharRegex().Replace(uid, "_");

            return $"{apiUrl}{GetDeclaringTypeFullName(uid)}.html#{anchor}";
        }

        /// <summary>
        /// Returns the full name of the type that declares a member, read from the member's uid.
        /// </summary>
        /// <remarks>
        /// A member uid is <c>Namespace.Type.Member</c>, followed for a method by its parameter list and, for a
        /// conversion operator, by its return type: <c>Namespace.Type.op_Implicit(Namespace.Source)~Namespace.Target</c>.
        /// The parameter list can hold dots, so it is removed first; the declaring type is then everything before the
        /// last dot. The member's display name is not used: it differs from its uid for constructors (<c>#ctor</c>),
        /// operators (<c>op_Equality</c>), indexers (<c>Item</c>) and finalizers (<c>Finalize</c>).
        /// </remarks>
        /// <example>
        /// <c>UnityEngine.InputSystem.InputActionMap.#ctor(System.String)</c> gives <c>UnityEngine.InputSystem.InputActionMap</c>.
        /// </example>
        private static string GetDeclaringTypeFullName(string memberUid)
        {
            int parameterListStart = memberUid.IndexOf('(');
            string memberFullName = parameterListStart < 0 ? memberUid : memberUid[..parameterListStart];

            int memberNameStart = memberFullName.LastIndexOf('.');

            return memberNameStart < 0 ? string.Empty : memberFullName[..memberNameStart];
        }

        private static string FixUnity(string apiUrl, string type, string uid, IEnumerable<string> hrefNamespacesToTrim)
        {
            string href;

            // Namespaces point to documentation index
            if (type.Equals("N"))
            {
                href = "index";
            }
            else
            {
                href = uid;

                foreach (string hrefNamespaceToTrim in hrefNamespacesToTrim)
                {
                    href = href.Replace(hrefNamespaceToTrim + ".", string.Empty);
                }

                // Fix href of constructors
                href = href.Replace(".#ctor", "-ctor");

                // Fix href of generics
                href = GenericHrefRegex().Replace(href, string.Empty);
                href = href.Replace("`", "_");

                // Fix href of methods
                href = MethodHrefPointerRegex().Replace(href, string.Empty);
                href = MethodHrefRegex().Replace(href, string.Empty);

                // Fix href of operator
                if (type.Equals("M") && uid.Contains(".op_"))
                {
                    href = href.Replace(".op_", ".operator_");

                    href = href.Replace(".operator_Subtraction", ".operator_subtract");
                    href = href.Replace(".operator_Multiply", ".operator_multiply");
                    href = href.Replace(".operator_Division", ".operator_divide");
                    href = href.Replace(".operator_Addition", ".operator_add");
                    href = href.Replace(".operator_Equality", ".operator_eq");
                    href = href.Replace(".operator_Implicit~", ".operator_");
                }

                // Fix href of properties
                if (type.Equals("F") || type.Equals("M") || type.Equals("P"))
                {
                    href = PropertyHrefRegex().Replace(href, "-$1");
                }
            }

            return apiUrl + href + ".html";
        }

        [GeneratedRegex(@"`{2}\d")]
        private static partial Regex GenericHrefRegex();

        [GeneratedRegex(@"\*$")]
        private static partial Regex MethodHrefPointerRegex();

        [GeneratedRegex(@"\(.*\)")]
        private static partial Regex MethodHrefRegex();

        [GeneratedRegex(@"\.([a-z].*)$")]
        private static partial Regex PropertyHrefRegex();

        [GeneratedRegex(@"\W")]
        private static partial Regex NonWordCharRegex();
    }
}
