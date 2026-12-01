// ============================================================================
// وصف الملف
// يحتوي هذا الملف على مولد الشيفرة الخاص بربط الاب بالابناء
// clsChildrenPropertyGenerator
// يفحص المولد جميع الفئات ويبحث عن الخصائص العامة من نوع مجموعة
// ICollection
// ثم يولد دالة تضيف الابن الى مجموعة الاب
// ويسجلها وقت تحميل الوحدة في
// clsParentChildRegistryCache
// تستخدمها دوال الشجرة في المنفذ لربط نتائج الاستعلام
// ============================================================================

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

// ============================================================================
// وصف الملف
// يحتوي هذا الملف على مولد الشيفرة الخاص بالمابرز
// clsMapperGenerator
// يبحث المولد عن الفئات التي عليها السمة
// GenerateMappersForAttribute
// ثم يقرأ خصائص كل كيان مطلوب ويولد دالة تحويل من
// SqlDataReader
// الى الكيان ويسجلها وقت تحميل الوحدة في مخزن المابرز
// clsMapperRegistry
// النماذج الوسيطة المستخدمة داخل خط المولد نصوص فقط
// حتى يعمل نظام التخزين المؤقت التزايدي بشكل صحيح
// ============================================================================

namespace DBHelper.Generators
{
    /// <summary>
    /// مولد المابرز
    /// clsMapperGenerator
    /// يولد وقت البناء دوال تحويل صفوف القارئ الى كيانات
    /// </summary>
    [Generator(LanguageNames.CSharp)]
    public sealed class clsMapperGenerator : IIncrementalGenerator
    {
        #region =============================( الثوابت والحقول )=============================

        /// <summary>الاسم الكامل لسمة طلب التوليد</summary>
        private const string __AttributeName = "DBHelper.GenerateMappersForAttribute";

        /// <summary>الاسم الكامل لسمة اسم العمود</summary>
        private const string __ColumnAttr = "DBHelper.ColumnAttribute";

        /// <summary>الاسم الكامل لسمة استثناء الخاصية</summary>
        private const string __NotMappedAttr = "DBHelper.NotMappedAttribute";

        /// <summary>صيغة عرض الانواع بالاسم الكامل مع الانواع الخاصة</summary>
        private static readonly SymbolDisplayFormat __typeFormat =
            SymbolDisplayFormat.FullyQualifiedFormat
                .WithMiscellaneousOptions(
                    SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
                    SymbolDisplayMiscellaneousOptions.UseSpecialTypes);

        #endregion

        //#region =============================( نقطة التهيئة )=============================

        ///// <summary>
        ///// تهيئة خط المولد وتسجيل مخرجات المصدر
        ///// </summary>
        ///// <param name="context">سياق التهيئة</param>
        //public void Initialize(IncrementalGeneratorInitializationContext context)
        //{
        //    // بناء خط البحث عن الفئات التي عليها السمة المطلوبة
        //    var models = context.SyntaxProvider
        //        .ForAttributeWithMetadataName(
        //            __AttributeName,
        //            predicate: static (node, _) => node is ClassDeclarationSyntax or RecordDeclarationSyntax,
        //            transform: static (ctx, ct) => __ExtractModels(ctx, ct))
        //        .SelectMany(static (list, _) => list)
        //        .Collect();

        //    // تسجيل توليد الملف النهائي من النماذج المجمعة
        //    context.RegisterSourceOutput(models, static (spc, items) =>
        //    {
        //        var source = __GenerateSource(items);

        //        // اضافة الملف فقط عند وجود محتوى
        //        if (source is not null)
        //            spc.AddSource("MapperRegistration.g.cs", source);
        //    });
        //}

        //#endregion

        #region =============================( نقطة التهيئة )=============================

        /// <summary>
        /// تهيئة خط المولد وتسجيل مخرجات المصدر
        /// </summary>
        /// <param name="context">سياق التهيئة</param>
        public void Initialize(IncrementalGeneratorInitializationContext context)
        {
            // البحث عن الفئات التي تحمل سمة توليد المابرز
            var models = context.SyntaxProvider
                .ForAttributeWithMetadataName(
                    __AttributeName,
                    predicate: static (node, _) =>
                        node is ClassDeclarationSyntax or RecordDeclarationSyntax,
                    transform: static (ctx, ct) => __ExtractModels(ctx, ct))
                .SelectMany(static (list, _) => list)
                .Collect();

            // توليد ملف التسجيل
            context.RegisterSourceOutput(models, static (spc, items) =>
            {
                var source = __GenerateSource(items);

                if (source is not null)
                    spc.AddSource("MapperRegistration.g.cs", source);
            });
        }

        #endregion

        #region =============================( اكتشاف أنواع المستودع )=============================

        /// <summary>
        /// يكتشف أنواع الكيانات المستخدمة في عمليات القراءة داخل المستودع
        /// </summary>
        /// <param name="repository">رمز المستودع</param>
        /// <param name="compilation">التجميع الحالي</param>
        /// <param name="ct">رمز الإلغاء</param>
        /// <returns>الأنواع المكتشفة بدون تكرار</returns>
        private static ImmutableArray<INamedTypeSymbol> __DiscoverRepositoryTypes(
            INamedTypeSymbol repository,
            Compilation compilation,
            CancellationToken ct)
        {
            var result = ImmutableArray.CreateBuilder<INamedTypeSymbol>();

            // استخدام المقارنة الرمزية لتجنب تكرار النوع
            var seen = new HashSet<INamedTypeSymbol>(
                SymbolEqualityComparer.Default);

            // المرور على جميع ملفات الفئة بما فيها partial
            foreach (var syntaxReference in repository.DeclaringSyntaxReferences)
            {
                ct.ThrowIfCancellationRequested();

                if (syntaxReference.GetSyntax(ct) is not TypeDeclarationSyntax declaration)
                    continue;

                var semanticModel = compilation.GetSemanticModel(
                    declaration.SyntaxTree);

                // البحث عن استدعاءات الدوال داخل المستودع
                foreach (var invocation in declaration.DescendantNodes()
                             .OfType<InvocationExpressionSyntax>())
                {
                    ct.ThrowIfCancellationRequested();

                    // الحصول على الدالة الفعلية بعد حل الـ Overload
                    if (semanticModel.GetSymbolInfo(invocation, ct).Symbol
                        is not IMethodSymbol method)
                        continue;

                    // تجاهل الدوال التي ليست عمليات قراءة CRUD
                    if (!__IsCrudReadMethod(method))
                        continue;

                    // استخراج جميع معاملات النوع
                    foreach (var typeArgument in method.TypeArguments)
                    {
                        ct.ThrowIfCancellationRequested();

                        if (typeArgument is not INamedTypeSymbol named)
                            continue;

                        // لا نحتاج الأنواع العامة المفتوحة
                        if (named.IsUnboundGenericType)
                            continue;

                        if (seen.Add(named))
                            result.Add(named);
                    }
                }
            }

            return result
                .OrderBy(
                    x => x.ToDisplayString(__typeFormat),
                    StringComparer.Ordinal)
                .ToImmutableArray();
        }

        /// <summary>
        /// يتحقق من أن الدالة المستدعاة إحدى عمليات القراءة المدعومة في CRUD
        /// </summary>
        /// <param name="method">رمز الدالة</param>
        /// <returns>صحيح إذا كانت عملية قراءة</returns>
        private static bool __IsCrudReadMethod(IMethodSymbol method)
        {
            var containingType = method.ContainingType;

            if (containingType is null)
                return false;

            // الاقتصار على خدمات CRUD المعروفة
            string typeName = containingType.Name;

            if (typeName != "CRUD" && typeName != "sCRUD")
                return false;

            // منع التقاط أنواع أخرى تحمل الاسم نفسه في Namespace مختلف
            if (containingType.ContainingNamespace.ToDisplayString() != "DBHelper")
                return false;

            return method.Name switch
            {
                // قراءة عنصر واحد
                "GetAsync" => true,
                "GetOneAsync" => true,
                "GetByColumnValueAsync" => true,
                "GetOneByColumnValueAsync" => true,

                // قراءة القوائم
                "GetAllAsync" => true,
                "GetAllAsListAsync" => true,

                // النتائج المتعددة
                "GetListsAsync" => true,

                // شجرة الأب والأبناء
                "GetParentChildTreeAsync" => true,

                _ => false
            };
        }

        #endregion

        #region =============================( استخراج النماذج )=============================

        /// <summary>
        /// يستخرج نماذج المابرز من فئة المستودع
        /// يدعم التحديد اليدوي والاكتشاف التلقائي
        /// </summary>
        /// <param name="ctx">سياق السمة</param>
        /// <param name="ct">رمز الإلغاء</param>
        /// <returns>قائمة نماذج المابرز</returns>
        private static ImmutableArray<__nclsMapperModel> __ExtractModels(
            GeneratorAttributeSyntaxContext ctx,
            CancellationToken ct)
        {
            var result = ImmutableArray.CreateBuilder<__nclsMapperModel>();

            if (ctx.TargetSymbol is not INamedTypeSymbol repository)
                return result.ToImmutable();

            var compilation = ctx.SemanticModel.Compilation;

            bool autoDiscover = false;

            #region ------------------( استخراج الأنواع اليدوية )------------------

            foreach (var attr in ctx.Attributes)
            {
                ct.ThrowIfCancellationRequested();

                if (attr.ConstructorArguments.Length != 1)
                    continue;

                var argument = attr.ConstructorArguments[0];

                if (argument.Kind != TypedConstantKind.Array)
                    continue;

                // المصفوفة الفارغة تعني الاكتشاف التلقائي
                if (argument.Values.IsDefaultOrEmpty)
                {
                    autoDiscover = true;
                    continue;
                }

                // الأنواع المحددة يدويا
                foreach (var value in argument.Values)
                {
                    ct.ThrowIfCancellationRequested();

                    if (value.Value is not INamedTypeSymbol named)
                        continue;

                    var model = __BuildModel(named, compilation, ct);

                    if (model is not null)
                        result.Add(model);
                }
            }

            #endregion

            #region ------------------( الاكتشاف التلقائي )------------------

            if (autoDiscover)
            {
                var discovered = __DiscoverRepositoryTypes(
                    repository,
                    compilation,
                    ct);

                foreach (var type in discovered)
                {
                    ct.ThrowIfCancellationRequested();

                    var model = __BuildModel(type, compilation, ct);

                    if (model is not null)
                        result.Add(model);
                }
            }

            #endregion

            return result.ToImmutable();
        }

        /// <summary>
        /// يبني نموذج التوليد لكيان واحد
        /// </summary>
        /// <param name="type">نوع الكيان</param>
        /// <param name="compilation">التجميع الحالي</param>
        /// <param name="ct">رمز الالغاء</param>
        /// <returns>النموذج او فارغ اذا لم يكن الكيان صالحا</returns>
        private static __nclsMapperModel? __BuildModel(INamedTypeSymbol type, Compilation compilation, CancellationToken ct)
        {
            // يجب ان يكون الكيان فئة غير مجردة
            if (type.TypeKind != TypeKind.Class || type.IsAbstract) return null;

            // يجب ان يكون الكيان مرئيا للشيفرة المولدة
            if (!compilation.IsSymbolAccessibleWithin(type, compilation.Assembly)) return null;

            // البحث عن بان بدون معاملات يمكن الوصول اليه
            bool hasCtor = false;
            foreach (var ctor in type.InstanceConstructors)
            {
                if (ctor.Parameters.Length == 0 && compilation.IsSymbolAccessibleWithin(ctor, compilation.Assembly))
                {
                    hasCtor = true;
                    break;
                }
            }

            // لا يمكن انشاء الكيان بدون بان مناسب
            if (!hasCtor) return null;

            var assignments = ImmutableArray.CreateBuilder<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            // المرور على الكيان وفئاته الاساسية لقراءة الخصائص الموروثة
            for (INamedTypeSymbol? current = type;
                 current is not null && current.SpecialType != SpecialType.System_Object;
                 current = current.BaseType)
            {
                foreach (var member in current.GetMembers())
                {
                    ct.ThrowIfCancellationRequested();

                    // نتعامل مع الخصائص فقط
                    if (member is not IPropertySymbol prop) continue;

                    // نتجاهل الخصائص الساكنة والمفهرسات
                    if (prop.IsStatic || prop.IsIndexer) continue;

                    // الخاصية المعرفة في فئة اقرب تحجب الخاصية الموروثة بنفس الاسم
                    if (!seen.Add(prop.Name)) continue;

                    // نتجاهل الخصائص غير العامة
                    if (prop.DeclaredAccessibility != Accessibility.Public) continue;

                    // نحتاج الى قراءة وكتابة عامتين
                    if (prop.GetMethod is null || prop.SetMethod is null) continue;
                    if (prop.SetMethod.DeclaredAccessibility != Accessibility.Public) continue;

                    // نتجاهل الخصائص المستثناة بالسمة
                    if (__HasAttribute(prop, __NotMappedAttr)) continue;

                    var columnName = __GetColumnName(prop);
                    var readerCall = __GetReaderCall(prop.Type, columnName);

                    // نتجاهل الانواع غير المدعومة
                    if (readerCall is null) continue;

                    assignments.Add(__EscapeIdentifier(prop.Name) + " = " + readerCall + ",");
                }
            }

            // لا فائدة من مابر بدون اي تعيين
            if (assignments.Count == 0) return null;

            return new __nclsMapperModel(type.ToDisplayString(__typeFormat), assignments.ToImmutable());
        }

        #endregion

        //#region =============================( استخراج النماذج )=============================

        /////// <summary>
        /////// يستخرج نماذج الكيانات المطلوبة من سمات فئة واحدة
        /////// </summary>
        /////// <param name="ctx">سياق السمة</param>
        /////// <param name="ct">رمز الالغاء</param>
        /////// <returns>قائمة النماذج الصالحة للتوليد</returns>
        ////private static ImmutableArray<__nclsMapperModel> __ExtractModels(GeneratorAttributeSyntaxContext ctx, CancellationToken ct)
        ////{
        ////    var result = ImmutableArray.CreateBuilder<__nclsMapperModel>();
        ////    var compilation = ctx.SemanticModel.Compilation;

        ////    foreach (var attr in ctx.Attributes)
        ////    {
        ////        ct.ThrowIfCancellationRequested();

        ////        // التاكد ان السمة تحتوي على مصفوفة انواع واحدة
        ////        if (attr.ConstructorArguments.Length != 1 ||
        ////            attr.ConstructorArguments[0].Kind != TypedConstantKind.Array) continue;

        ////        foreach (var t in attr.ConstructorArguments[0].Values)
        ////        {
        ////            // تجاهل اي قيمة ليست نوعا مسمى
        ////            if (t.Value is not INamedTypeSymbol named) continue;

        ////            var model = __BuildModel(named, compilation, ct);

        ////            // اضافة النموذج اذا كان قابلا للتوليد
        ////            if (model is not null) result.Add(model);
        ////        }
        ////    }

        ////    return result.ToImmutable();
        ////}

        //#endregion

        #region =============================( دوال التحليل المساعدة )=============================

        /// <summary>يتحقق من وجود سمة بالاسم الكامل على رمز</summary>
        private static bool __HasAttribute(ISymbol symbol, string attributeFullName)
            => symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == attributeFullName);

        /// <summary>يعيد اسم العمود من السمة او اسم الخاصية عند غيابها</summary>
        private static string __GetColumnName(IPropertySymbol prop)
        {
            foreach (var attr in prop.GetAttributes())
            {
                // تجاهل السمات الاخرى
                if (attr.AttributeClass?.ToDisplayString() != __ColumnAttr) continue;

                // قراءة الاسم من معامل البان
                if (attr.ConstructorArguments.Length == 1 && attr.ConstructorArguments[0].Value is string s)
                    return s;
            }

            return prop.Name;
        }

        /// <summary>يضيف علامة الحجز للاسماء المطابقة للكلمات المفتاحية</summary>
        private static string __EscapeIdentifier(string name)
            => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None ? "@" + name : name;

        /// <summary>
        /// يبني تعبير القراءة من القارئ حسب نوع الخاصية
        /// </summary>
        /// <param name="type">نوع الخاصية</param>
        /// <param name="columnName">اسم العمود</param>
        /// <returns>نص التعبير او فارغ اذا كان النوع غير مدعوم</returns>
        private static string? __GetReaderCall(ITypeSymbol type, string columnName)
        {
            bool isNullable = false;
            ITypeSymbol underlying = type;

            // فك النوع القابل للفراغ من القيم
            if (type is INamedTypeSymbol n && n.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T)
            {
                isNullable = true;
                underlying = n.TypeArguments[0];
            }

            // تحديد حالة القابلية للفراغ للانواع المرجعية
            bool isAnnotatedRef = type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated;
            bool isNotAnnotatedRef = type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.NotAnnotated;
            if (isAnnotatedRef) isNullable = true;

            var literal = SymbolDisplay.FormatLiteral(columnName, true);

            // حالة التعداد
            if (underlying.TypeKind == TypeKind.Enum)
            {
                var enumFull = underlying.ToDisplayString(__typeFormat);
                return isNullable
                    ? "r.GetNullableEnum<" + enumFull + ">(" + literal + ")"
                    : "r.GetEnum<" + enumFull + ">(" + literal + ")";
            }

            // حالة النص
            if (underlying.SpecialType == SpecialType.System_String)
                return isNotAnnotatedRef ? "r.GetNotNullString(" + literal + ")" : "r.GetString(" + literal + ")";

            // حالة مصفوفة البايتات
            if (underlying is IArrayTypeSymbol arr && arr.Rank == 1 && arr.ElementType.SpecialType == SpecialType.System_Byte)
                return isNotAnnotatedRef ? "r.GetNotNullBinary(" + literal + ")" : "r.GetBinary(" + literal + ")";

            // بقية الانواع البسيطة
            var suffix = __GetSimpleSuffix(underlying);
            if (suffix is null) return null;

            return "r.Get" + (isNullable ? "Nullable" : string.Empty) + suffix + "(" + literal + ")";
        }

        /// <summary>يعيد لاحقة اسم دالة القراءة للنوع او فارغ اذا لم يكن مدعوما</summary>
        private static string? __GetSimpleSuffix(ITypeSymbol type)
        {
            // الانواع الخاصة في اللغة
            switch (type.SpecialType)
            {
                case SpecialType.System_Boolean: return "Boolean";
                case SpecialType.System_Byte: return "Byte";
                case SpecialType.System_SByte: return "SByte";
                case SpecialType.System_Int16: return "Short";
                case SpecialType.System_UInt16: return "UShort";
                case SpecialType.System_Int32: return "Int";
                case SpecialType.System_UInt32: return "UInt";
                case SpecialType.System_Int64: return "Long";
                case SpecialType.System_UInt64: return "ULong";
                case SpecialType.System_Single: return "Float";
                case SpecialType.System_Double: return "Double";
                case SpecialType.System_Decimal: return "Decimal";
                case SpecialType.System_Char: return "Char";
                case SpecialType.System_DateTime: return "DateTime";
            }

            // الانواع المعروفة بالاسم الكامل
            switch (type.ToDisplayString(__typeFormat))
            {
                case "global::System.DateTimeOffset": return "DateTimeOffset";
                case "global::System.TimeSpan": return "TimeSpan";
                case "global::System.Guid": return "Guid";
                case "global::System.DateOnly": return "DateOnly";
                case "global::System.TimeOnly": return "TimeOnly";
            }

            return null;
        }

        #endregion

        #region =============================( توليد المصدر )=============================

        /// <summary>
        /// يولد نص ملف التسجيل من جميع النماذج
        /// </summary>
        /// <param name="models">النماذج المجمعة</param>
        /// <returns>نص الملف او فارغ اذا لم يوجد شيء</returns>
        private static string? __GenerateSource(ImmutableArray<__nclsMapperModel> models)
        {
            // لا يوجد شيء للتوليد
            if (models.IsDefaultOrEmpty) return null;

            var seen = new HashSet<string>(StringComparer.Ordinal);
            var sb = new StringBuilder();

            #region ------------------( رأس الملف )------------------

            sb.AppendLine("// <auto-generated />");
            sb.AppendLine("#nullable enable");
            sb.AppendLine("using System;");
            sb.AppendLine("namespace DBHelper.Generated");
            sb.AppendLine("{");
            sb.AppendLine("    internal static class clsMapperRegistration");
            sb.AppendLine("    {");
            sb.AppendLine("        [global::System.Runtime.CompilerServices.ModuleInitializer]");
            sb.AppendLine("        internal static void Initialize()");
            sb.AppendLine("        {");

            #endregion

            #region ------------------( جسم التسجيل )------------------

            int count = 0;
            foreach (var model in models.OrderBy(m => m.TypeFullName, StringComparer.Ordinal))
            {
                // تجاهل النوع المكرر
                if (!seen.Add(model.TypeFullName)) continue;

                sb.AppendLine("            global::DBHelper.Runtime.clsMapperRegistry.Register<" + model.TypeFullName + ">(");
                sb.AppendLine("                static r => new " + model.TypeFullName);
                sb.AppendLine("                {");
                foreach (var line in model.Assignments)
                    sb.AppendLine("                    " + line);
                sb.AppendLine("                });");
                count++;
            }

            #endregion

            #region ------------------( ذيل الملف )------------------

            sb.AppendLine("        }");
            sb.AppendLine("    }");
            sb.AppendLine("}");

            #endregion

            return count > 0 ? sb.ToString() : null;
        }

        #endregion

        #region =============================( النماذج الوسيطة )=============================

        /// <summary>
        /// نموذج مابر لكيان واحد
        /// __nclsMapperModel
        /// يحتوي على الاسم الكامل للنوع وسطور التعيين
        /// ويدعم المقارنة بالقيمة لعمل التخزين المؤقت
        /// </summary>
        private sealed class __nclsMapperModel : IEquatable<__nclsMapperModel>
        {
            /// <summary>الاسم الكامل للنوع</summary>
            public string TypeFullName { get; }

            /// <summary>سطور التعيين المولدة</summary>
            public ImmutableArray<string> Assignments { get; }

            /// <summary>ينشئ النموذج</summary>
            public __nclsMapperModel(string typeFullName, ImmutableArray<string> assignments)
            {
                TypeFullName = typeFullName;
                Assignments = assignments;
            }

            /// <summary>مقارنة بالقيمة مع نموذج اخر</summary>
            public bool Equals(__nclsMapperModel? other)
            {
                // الفارغ لا يساوي شيئا
                if (other is null) return false;

                // نفس المرجع يعني التساوي
                if (ReferenceEquals(this, other)) return true;

                // مقارنة اسم النوع
                if (!string.Equals(TypeFullName, other.TypeFullName, StringComparison.Ordinal)) return false;

                // مقارنة عدد السطور
                if (Assignments.Length != other.Assignments.Length) return false;

                // مقارنة كل سطر
                for (int i = 0; i < Assignments.Length; i++)
                    if (!string.Equals(Assignments[i], other.Assignments[i], StringComparison.Ordinal)) return false;

                return true;
            }

            /// <summary>مقارنة بالقيمة مع كائن عام</summary>
            public override bool Equals(object? obj) => Equals(obj as __nclsMapperModel);

            /// <summary>حساب الشيفرة التجزئة</summary>
            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = TypeFullName.GetHashCode();
                    foreach (var a in Assignments) hash = (hash * 31) + a.GetHashCode();
                    return hash;
                }
            }
        }

        #endregion
    }
}