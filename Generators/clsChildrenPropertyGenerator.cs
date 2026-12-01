using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using System.Threading;

namespace DBHelper.Generators
{
    /// <summary>
    /// مولد ربط الاب بالابناء
    /// clsChildrenPropertyGenerator
    /// يولد دوال اضافة الابن الى مجموعة الاب
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class clsChildrenPropertyGenerator : IIncrementalGenerator
    {
        #region =============================( نقطة التهيئة )=============================

        /// <summary>
        /// تهيئة خط المولد وتسجيل مخرجات المصدر
        /// </summary>
        /// <param name="context">سياق التهيئة</param>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // بناء خط البحث عن الفئات المرشحة
            var candidates = context.SyntaxProvider
                .CreateSyntaxProvider(
                    predicate: static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
                    transform: static (ctx, ct) => __ExtractModel(ctx, ct))
                .Where(static x => x is not null)
                .Collect();

            // تسجيل توليد الملف النهائي
            context.RegisterSourceOutput(candidates, static (spc, items) =>
            {
                var source = __GenerateSource(items);

                // اضافة الملف فقط عند وجود محتوى
                if (source is not null)
                    spc.AddSource("ParentChildRegistration.g.cs", source);
            });
        }

        #endregion

        #region =============================( استخراج النماذج )=============================

        /// <summary>
        /// يستخرج نموذج مجموعات الابناء من فئة واحدة
        /// </summary>
        /// <param name="ctx">سياق الصياغة</param>
        /// <param name="ct">رمز الالغاء</param>
        /// <returns>النموذج او فارغ اذا لم توجد مجموعات صالحة</returns>
        private static __nclsTypeModel? __ExtractModel(GeneratorSyntaxContext ctx, CancellationToken ct)
        {
            // الحصول على رمز النوع
            if (ctx.SemanticModel.GetDeclaredSymbol(ctx.Node, ct) is not INamedTypeSymbol typeSymbol) return null;

            // نقبل الفئات فقط
            if (typeSymbol.TypeKind != TypeKind.Class) return null;

            // نتجاهل الفئات المجردة والعامة بمعاملات نوع
            if (typeSymbol.IsAbstract || typeSymbol.IsGenericType) return null;

            var compilation = ctx.SemanticModel.Compilation;

            // الفئة يجب ان تكون مرئية للشيفرة المولدة
            if (!compilation.IsSymbolAccessibleWithin(typeSymbol, compilation.Assembly)) return null;

            var parentFull = typeSymbol.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);
            var collections = ImmutableArray.CreateBuilder<__nclsCollectionModel>();

            foreach (var member in typeSymbol.GetMembers())
            {
                ct.ThrowIfCancellationRequested();

                // نتعامل مع الخصائص فقط
                if (member is not IPropertySymbol prop) continue;

                // نتجاهل الخصائص الساكنة والمفهرسات
                if (prop.IsStatic || prop.IsIndexer) continue;

                // نحتاج خاصية عامة قابلة للقراءة
                if (prop.DeclaredAccessibility != Accessibility.Public) continue;
                if (prop.GetMethod is null) continue;

                // استخراج نوع عنصر المجموعة
                var childType = __TryGetCollectionElementType(prop.Type);
                if (childType is null) continue;

                // الابن يجب ان يكون فئة حقيقية وليس نوعا خاصا مثل النص
                if (childType.TypeKind != TypeKind.Class || childType.SpecialType != SpecialType.None) continue;

                // الابن يجب ان يكون مرئيا للشيفرة المولدة
                if (!compilation.IsSymbolAccessibleWithin(childType, compilation.Assembly)) continue;

                var childFull = childType.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

                // الخاصية قابلة للتعيين اذا كان معين الكتابة عاما وليس للتهيئة فقط
                bool isSettable = prop.SetMethod is not null
                    && prop.SetMethod.DeclaredAccessibility == Accessibility.Public
                    && !prop.SetMethod.IsInitOnly;

                // تعبير انشاء المجموعة عند كونها فارغة
                string? create = isSettable ? __GetInstantiation(prop.Type, childFull) : null;

                collections.Add(new __nclsCollectionModel(prop.Name, parentFull, childFull, create));
            }

            // لا يوجد شيء للتسجيل
            if (collections.Count == 0) return null;

            return new __nclsTypeModel(collections.ToImmutable());
        }

        /// <summary>
        /// يستخرج نوع عنصر المجموعة من نوع الخاصية
        /// </summary>
        /// <param name="propType">نوع الخاصية</param>
        /// <returns>نوع العنصر او فارغ اذا لم تكن مجموعة</returns>
        private static INamedTypeSymbol? __TryGetCollectionElementType(ITypeSymbol propType)
        {
            // المصفوفات لا تقبل الاضافة
            if (propType.TypeKind == TypeKind.Array) return null;

            // حالة ان النوع نفسه واجهة المجموعة
            if (propType is INamedTypeSymbol named &&
                named.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T)
                return named.TypeArguments[0] as INamedTypeSymbol;

            // حالة ان النوع ينفذ واجهة المجموعة
            foreach (var iface in propType.AllInterfaces)
                if (iface.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_ICollection_T)
                    return iface.TypeArguments[0] as INamedTypeSymbol;

            return null;
        }

        /// <summary>
        /// يبني تعبير انشاء مجموعة مناسبة لنوع الخاصية
        /// </summary>
        /// <param name="propType">نوع الخاصية</param>
        /// <param name="childFull">الاسم الكامل لنوع الابن</param>
        /// <returns>نص التعبير او فارغ اذا لم يمكن انشاؤها</returns>
        private static string? __GetInstantiation(ITypeSymbol propType, string childFull)
        {
            // نحتاج نوعا مسمى
            if (propType is not INamedTypeSymbol named) return null;

            // حالة الواجهات
            if (named.TypeKind == TypeKind.Interface)
            {
                var def = named.OriginalDefinition.SpecialType;

                // الواجهتان القابلتان للانشاء بقائمة
                if (def == SpecialType.System_Collections_Generic_ICollection_T ||
                    def == SpecialType.System_Collections_Generic_IList_T)
                    return "new global::System.Collections.Generic.List<" + childFull + ">()";

                return null;
            }

            // حالة الفئات غير المجردة ذات البان العام بدون معاملات
            if (named.TypeKind == TypeKind.Class && !named.IsAbstract)
            {
                foreach (var ctor in named.InstanceConstructors)
                    if (ctor.Parameters.Length == 0 && ctor.DeclaredAccessibility == Accessibility.Public)
                        return "new " + named.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat) + "()";
            }

            return null;
        }

        /// <summary>يضيف علامة الحجز للاسماء المطابقة للكلمات المفتاحية</summary>
        private static string __EscapeIdentifier(string name)
            => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

        #endregion

        #region =============================( توليد المصدر )=============================

        /// <summary>
        /// يولد نص ملف التسجيل من جميع النماذج
        /// </summary>
        /// <param name="items">النماذج المجمعة</param>
        /// <returns>نص الملف او فارغ اذا لم يوجد شيء</returns>
        private static string? __GenerateSource(ImmutableArray<__nclsTypeModel?> items)
        {
            // تجميع كل المجموعات من كل الانواع
            var all = new List<__nclsCollectionModel>();
            foreach (var item in items)
            {
                if (item is null) continue;
                all.AddRange(item.Collections);
            }

            // لا يوجد شيء للتوليد
            if (all.Count == 0) return null;

            // ترتيب ثابت للحصول على مخرجات قابلة للتكرار
            var ordered = all
                .OrderBy(x => x.ParentTypeFullName, StringComparer.Ordinal)
                .ThenBy(x => x.ChildTypeFullName, StringComparer.Ordinal)
                .ThenBy(x => x.PropertyName, StringComparer.Ordinal)
                .ToList();

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var sb = new StringBuilder();

            #region ------------------( رأس الملف )------------------

            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("#nullable enable");
            sb.AppendLine("using System;");
            sb.AppendLine("namespace DBHelper.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class clsParentChildRegistration");
            sb.AppendLine("    {");
            sb.AppendLine("        [global::System.Runtime.CompilerServices.ModuleInitializer]");
            sb.AppendLine("        internal static void Initialize()");
            sb.AppendLine("        {");

            #endregion

            #region ------------------( جسم التسجيل )------------------

            foreach (var c in ordered)
            {
                // الربط مفتاحه الاب والابن معا فنكتفي بالخاصية الاولى
                if (!seen.Add(c.ParentTypeFullName + "|" + c.ChildTypeFullName)) continue;

                var prop = __EscapeIdentifier(c.PropertyName);
                var collectionType = "global::System.Collections.Generic.ICollection<" + c.ChildTypeFullName + ">";

                sb.AppendLine("            global::DBHelper.Runtime.clsParentChildRegistryCache.Register<" + c.ParentTypeFullName + ", " + c.ChildTypeFullName + ">(");
                sb.AppendLine("                static (p, c) =>");
                sb.AppendLine("                {");

                if (c.CreateExpression is not null)
                {
                    // الخاصية قابلة للتعيين فننشئ المجموعة عند الحاجة
                    sb.AppendLine("                    if (p." + prop + " is null)");
                    sb.AppendLine("                        p." + prop + " = " + c.CreateExpression + ";");
                    sb.AppendLine("                    ((" + collectionType + ")p." + prop + ").Add(c);");
                }
                else
                {
                    // الخاصية غير قابلة للتعيين فنعتمد على كونها مهيأة مسبقا
                    var message = SymbolDisplay.FormatLiteral(
                        "Collection property '" + c.PropertyName + "' is null and cannot be assigned.", true);
                    sb.AppendLine("                    var list = (" + collectionType + "?)p." + prop + ";");
                    sb.AppendLine("                    if (list is null) throw new global::System.InvalidOperationException(" + message + ");");
                    sb.AppendLine("                    list.Add(c);");
                }

                sb.AppendLine("                });");
            }

            #endregion

            #region ------------------( ذيل الملف )------------------

            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            #endregion

            return sb.ToString();
        }

        #endregion

        #region =============================( النماذج الوسيطة )=============================

        /// <summary>
        /// نموذج مجموعة ابناء واحدة
        /// nclsCollectionModel
        /// نصوص فقط ليعمل التخزين المؤقت
        /// </summary>
        private sealed class __nclsCollectionModel : IEquatable<__nclsCollectionModel>
        {
            /// <summary>اسم الخاصية</summary>
            public string PropertyName { get; }

            /// <summary>الاسم الكامل لنوع الاب</summary>
            public string ParentTypeFullName { get; }

            /// <summary>الاسم الكامل لنوع الابن</summary>
            public string ChildTypeFullName { get; }

            /// <summary>تعبير انشاء المجموعة او فارغ اذا لم تكن الخاصية قابلة للتعيين</summary>
            public string? CreateExpression { get; }

            /// <summary>ينشئ النموذج</summary>
            public __nclsCollectionModel(string propertyName, string parentTypeFullName, string childTypeFullName, string? createExpression)
            {
                PropertyName = propertyName;
                ParentTypeFullName = parentTypeFullName;
                ChildTypeFullName = childTypeFullName;
                CreateExpression = createExpression;
            }

            /// <summary>مقارنة بالقيمة</summary>
            public bool Equals(__nclsCollectionModel? other)
            {
                // الفارغ لا يساوي شيئا
                if (other is null) return false;

                return string.Equals(PropertyName, other.PropertyName, StringComparison.Ordinal)
                    && string.Equals(ParentTypeFullName, other.ParentTypeFullName, StringComparison.Ordinal)
                    && string.Equals(ChildTypeFullName, other.ChildTypeFullName, StringComparison.Ordinal)
                    && string.Equals(CreateExpression, other.CreateExpression, StringComparison.Ordinal);
            }

            /// <summary>مقارنة بالقيمة مع كائن عام</summary>
            public override bool Equals(object? obj) => Equals(obj as __nclsCollectionModel);

            /// <summary>حساب الشيفرة التجزئة</summary>
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = PropertyName.GetHashCode();
                    hash = (hash * 31) + ParentTypeFullName.GetHashCode();
                    hash = (hash * 31) + ChildTypeFullName.GetHashCode();
                    hash = (hash * 31) + (CreateExpression?.GetHashCode() ?? 0);
                    return hash;
                }
            }
        }

        /// <summary>
        /// نموذج نوع واحد وجميع مجموعاته
        /// __nclsTypeModel
        /// </summary>
        private sealed class __nclsTypeModel : IEquatable<__nclsTypeModel>
        {
            /// <summary>مجموعات الابناء في النوع</summary>
            public ImmutableArray<__nclsCollectionModel> Collections { get; }

            /// <summary>ينشئ النموذج</summary>
            public __nclsTypeModel(ImmutableArray<__nclsCollectionModel> collections) => Collections = collections;

            /// <summary>مقارنة بالقيمة</summary>
            public bool Equals(__nclsTypeModel? other)
            {
                // الفارغ لا يساوي شيئا
                if (other is null) return false;

                // اختلاف العدد يعني عدم التساوي
                if (Collections.Length != other.Collections.Length) return false;

                // مقارنة كل عنصر
                for (int i = 0; i < Collections.Length; i++)
                    if (!Collections[i].Equals(other.Collections[i])) return false;

                return true;
            }

            /// <summary>مقارنة بالقيمة مع كائن عام</summary>
            public override bool Equals(object? obj) => Equals(obj as __nclsTypeModel);

            /// <summary>حساب الشيفرة التجزئة</summary>
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = 17;
                    foreach (var c in Collections) hash = (hash * 31) + c.GetHashCode();
                    return hash;
                }
            }
        }

        #endregion
    }
}