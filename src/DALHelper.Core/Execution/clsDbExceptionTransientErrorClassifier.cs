using System.Data.Common;
using DALHelper.Abstractions;

namespace DALHelper.Core.Execution;

/// <summary>
/// مصنف الخطا المؤقت الافتراضي مبني كليا على خاصية معيارية بمنصة دوت نت نفسها منذ إصدار خمسة لهذا السبب تحديدا حتى لا يحتاج منطق إعادة المحاولة كتابة رموز خطا خاصة بكل مزود يدويا سيكوال سيرفر وماي سيكوال وبوستجرس كلهم ينفذون هذه الخاصية فعليا لذلك يعاد استخدام نفس الكلاس للثلاثة أوراكل لا يشارك بهذه المبادرة فله مصنف خاص به
/// </summary>
internal sealed class clsDbExceptionTransientErrorClassifier : ITransientErrorClassifier
{
    public bool IsTransient(Exception exception) => exception switch
    {
        DbException dbException => dbException.IsTransient,
        TimeoutException => true,
        _ => false,
    };
}
