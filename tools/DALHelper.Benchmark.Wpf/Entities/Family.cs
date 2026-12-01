namespace DALHelper.Benchmark.Wpf.Entities;

// هرمية ثلاث مستويات GrandParent -> Parent -> Child لأغراض المقارنة فقط
// كل مستوى مفتاحه الأساسي باصطلاح {اسم النوع}Id وليس Id عاريا كما بمشروع العينة
// عمدا حتى يعمل استعلام الجوين الواحد بلا أي تصادم أسماء أعمدة بين المستويات الثلاث
// فلو كان كل مستوى يستخدم Id عاريا لتصادمت ثلاثة أعمدة مختلفة المعنى تحت اسم واحد
// بنفس الصف المجوين هذا لا يؤثر على استراتيجية النكست ريزلت لأنها تفصل كل مستوى
// بمجموعة نتيجة مستقلة أصلا لكنه يمنع الجوين تماما لهرمية بهذا العمق
//
// لنفس السبب بالضبط خاصية الاسم هنا GrandParentName / ParentName / ChildName وليست Name
// موحدة بكل المستويات الثلاث فرق هذا عن حالة GrandParentId المكرر ضمنيا بصفوف الأبناء
// أن قيمة GrandParentId فعلا متطابقة بكل صف مجوين بحكم شرط الجوين نفسه بينما اسم الجد
// واسم الأب واسم الابن قيم مختلفة تماما لا تتشارك شيئا فلو تشاركوا نفس اسم العمود
// (Name) لقرا كل من ماپر داتاهيلبر وقارئ ADO.NET الخام أول عمود بهذا الاسم فقط لكل
// الثلاثة (اسم الجد) خطا صامتا يصعب اكتشافه دابر وحده يسلم من هذا لأن آلية SplitOn
// الخاصة به تقسم الصف لنطاقات أعمدة صريحة أولا ثم تطابق الاسم داخل نطاقه فقط

/// <summary>الجد جذر الهرمية وله عدة آباء</summary>
public class clsGrandParent
{
    public int GrandParentId { get; set; }
    public string GrandParentName { get; set; } = string.Empty;
    public List<clsParent> Parents { get; set; } = new();
}

/// <summary>الأب مستوى وسطي وله عدة أبناء</summary>
public class clsParent
{
    public int ParentId { get; set; }
    public int GrandParentId { get; set; }
    public string ParentName { get; set; } = string.Empty;
    public List<clsChild> Children { get; set; } = new();
}

/// <summary>الابن ورقة الهرمية بلا أي مجموعة تحته</summary>
public class clsChild
{
    public int ChildId { get; set; }
    public int ParentId { get; set; }
    public string ChildName { get; set; } = string.Empty;
}

/// <summary>
/// نسخة مسطحة من صف أب بلا أي خاصية List إطلاقا تستخدم فقط بسيناريو الصف الواحد البسيط
/// clsParent الهرمية تحمل خاصية Children لذلك أي استعلام يطلبها كنوع جذر يحصل على ماپر التجميع الأثقل نسبيا حتى لو لم يعد الاستعلام أي عمود أبناء إطلاقا لأن المولد يبني الماپر من شكل النوع نفسه وقت الترجمة لا من نص السول وقت التشغيل
/// هذا النوع هنا يفصل سيناريو الصف الواحد البسيط عن ذلك تماما فيقارن أبسط مسار قراءة فعليا بأبسط مسار Dapper و ADO.NET الخام المكافئين بلا أي انحياز لصالح أي منهما
/// اسم الخاصية هنا Name عاديا بلا أي تمييز فهذا النوع مستقل تماما لا يظهر بأي صف مجوين مع أي نوع آخر فلا تصادم أصلا
/// </summary>
public class clsParentRow
{
    public int ParentId { get; set; }
    public int GrandParentId { get; set; }
    public string Name { get; set; } = string.Empty;
}
