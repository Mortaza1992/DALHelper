using Microsoft.Extensions.Logging;

namespace DALHelper.Abstractions.Internal;

/// <summary>
/// دوال المصنع الأربعة التي توفرها كل تجميعة مزود لنفسها بالإضافة لمصنع باني الباراميتر
/// هذا الريكورد هو المصنع المجرد فعليا clsDatabaseProvider هو العميل الذي يستهلكه و clsDbProviderRegistry هو مكان ربط نوع المزود بمصنعه
/// داخلي المستهلك العادي لا ينشئ أو يفحص واحدا من هؤلاء مباشرة أبدا فقط منشئ clsDatabaseProvider وتهيئة موديول كل مزود يلمسانه
/// </summary>
/// <remarks>
/// كان هذا الريكورد سابقا مقسوما لريكوردين clsDbProviderRegistration بمنفذات نصية فقط بلا مصنع باراميتر منفصل و clsStoredProcedureDbProviderRegistration بمنفذات غنية تقبل نوع الأمر
/// بعد خروج سكوليت من المكتبة كليا صار كل مزود مسجل حاليا يدعم الإجراءات المخزنة فعلا فلم يبق سبب لريكوردين منفصلين فدمجا هنا بريكورد واحد يحمل مصنع الباراميتر أيضا الذي كان محصورا بالريكورد النصي وحده سابقا
/// </remarks>
/// <param name="ParamsFactory">
/// ينشئ نسخة جديدة من باني الباراميتر الخاص بهذا المزود بالذات مثل
/// clsSqlParams أو clsMySqlParams
/// تستدعى هذه الدالة في كل مرة تقرا فيها خاصية clsDatabaseProvider.Params حتى لا تتراكم باراميترات استدعاء سابق فوق استدعاء جديد
/// </param>
internal sealed record clsDbProviderRegistration(
    Func<string, clsRetryOptions, ILogger, ICreateExecuter> CreateExecuterFactory,
    Func<string, clsRetryOptions, ILogger, IReadExecuter> ReadExecuterFactory,
    Func<string, clsRetryOptions, ILogger, IUpdateExecuter> UpdateExecuterFactory,
    Func<string, clsRetryOptions, ILogger, IDeleteExecuter> DeleteExecuterFactory,
    Func<IParams> ParamsFactory);
