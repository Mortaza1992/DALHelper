using System.Windows;
using DALHelper.Abstractions;
using DALHelper.Benchmark.Wpf.Benchmarking;
using DALHelper.Benchmark.Wpf.Repositories;

namespace DALHelper.Benchmark.Wpf;

/// <summary>
/// النافذة الرئيسية بأزرارها الأربعة تشغيل أمثلة ADO.NET الخام فقط أو DALHelper فقط أو Dapper فقط أو الثلاثة معا للمقارنة
/// كل تشغيل ينفذ فعليا على خيط خلفي عبر Task.Run حتى لا تتجمد الواجهة أثناء آلاف الاستدعاءات المتتالية
/// </summary>
public partial class MainWindow : Window
{
    private CancellationTokenSource? _cancellationTokenSource;

    public MainWindow()
    {
        InitializeComponent();
    }

    private async void RunAdoNetButton_Click(object sender, RoutedEventArgs e) =>
        await RunAsync(runAdoNet: true, runDALHelper: false, runDapper: false).ConfigureAwait(true);

    private async void RunDALHelperButton_Click(object sender, RoutedEventArgs e) =>
        await RunAsync(runAdoNet: false, runDALHelper: true, runDapper: false).ConfigureAwait(true);

    private async void RunDapperButton_Click(object sender, RoutedEventArgs e) =>
        await RunAsync(runAdoNet: false, runDALHelper: false, runDapper: true).ConfigureAwait(true);

    private async void RunComparisonButton_Click(object sender, RoutedEventArgs e) =>
        await RunAsync(runAdoNet: true, runDALHelper: true, runDapper: true).ConfigureAwait(true);

    private void CancelButton_Click(object sender, RoutedEventArgs e) => _cancellationTokenSource?.Cancel();

    private async Task RunAsync(bool runAdoNet, bool runDALHelper, bool runDapper)
    {
        if (!int.TryParse(IterationsTextBox.Text, out var iterations) || iterations <= 0)
        {
            MessageBox.Show(this, "أدخل عدد تكرارات صحيحا أكبر من صفر", "خطا بالإدخال", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var connectionString = ConnectionStringTextBox.Text;

        var results = clsBenchmarkRunner.CreateEmptyResults();
        ResultsGrid.ItemsSource = results;

        SetRunningState(true);
        _cancellationTokenSource = new CancellationTokenSource();

        // Progress<T> يلتقط سياق المزامنة (SynchronizationContext) الخاص بخيط الواجهة الآن وقت إنشائه
        // هنا وليس وقت الاستدعاء لاحقا من الخيط الخلفي لذلك Report يعيد التنفيذ لخيط الواجهة تلقائيا وبأمان
        var statusProgress = new Progress<string>(status => StatusTextBlock.Text = status);
        var uiThread = new Progress<Action>(action => action());

        try
        {
            await Task.Run(async () =>
            {
                clsDatabaseProvider.Configure(enDbProviderType.SqlServer, connectionString);

                var adoNetRepo = new clsAdoNetBenchmarkRepository(connectionString);
                var dalHelperRepo = new clsBenchmarkRepository(new clsDatabaseProvider(enDbProviderType.SqlServer));
                var dapperRepo = new clsDapperBenchmarkRepository(connectionString);
                var runner = new clsBenchmarkRunner(adoNetRepo, dalHelperRepo, dapperRepo, iterations);

                await runner.RunAsync(results, runAdoNet, runDALHelper, runDapper, statusProgress, uiThread, _cancellationTokenSource.Token)
                    .ConfigureAwait(false);
            }, _cancellationTokenSource.Token).ConfigureAwait(true);

            StatusTextBlock.Text = $"اكتمل التشغيل ({iterations:N0} تكرار لكل سيناريو)";
        }
        catch (OperationCanceledException) when (_cancellationTokenSource?.IsCancellationRequested == true)
        {
            // إلغاء حقيقي بضغطة زر إلغاء المستخدم فعلا وليس أي استثناء آخر من عائلة OperationCanceledException
            StatusTextBlock.Text = "تم إلغاء التشغيل";
        }
        catch (Exception ex)
        {
            // أي استثناء آخر هنا بما فيه OperationCanceledException/TaskCanceledException التي لم يسببها زر الإلغاء أصلا
            // (الحالة التي سببها زر الإلغاء فعلا التقطها الفرع أعلاه بالفعل عبر شرط when فلا تصل هنا إطلاقا)
            // فهذه الأخيرة تحديدا هي غالبا ما يرميه Microsoft.Data.SqlClient نفسه داخليا عند انتهاء مهلة الأمر
            // الافتراضية ثلاثون ثانية وهذا وارد جدا هنا فسيناريوها القائمة الكاملة يشغلان آلاف الاستدعاءات المتتالية
            // الحل زيادة Command Timeout و Connect Timeout بنص الاتصال أعلى النافذة وليس أي إعداد بكود هذا الملف
            StatusTextBlock.Text = "حدث خطا أثناء التشغيل";

            var message = ex is OperationCanceledException
                ? "انتهت مهلة أحد الاستدعاءات ولم يكن هذا إلغاء بضغطة الزر\n"
                  + "زد قيمتي Command Timeout و Connect Timeout بنص الاتصال أعلى النافذة (30 ثانية القيمة الافتراضية بلا أي منهما غالبا غير كافية لسيناريوهي القائمة الكاملة تحت ضغط آلاف الاستدعاءات المتتالية)\n\n"
                  + ex.Message
                : ex.Message;

            MessageBox.Show(this, message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            SetRunningState(false);
        }
    }

    private void SetRunningState(bool isRunning)
    {
        RunAdoNetButton.IsEnabled = !isRunning;
        RunDALHelperButton.IsEnabled = !isRunning;
        RunDapperButton.IsEnabled = !isRunning;
        RunComparisonButton.IsEnabled = !isRunning;
        CancelButton.IsEnabled = isRunning;
        ProgressIndicator.Visibility = isRunning ? Visibility.Visible : Visibility.Collapsed;

        if (isRunning)
            StatusTextBlock.Text = "جارِ التشغيل...";
    }
}
