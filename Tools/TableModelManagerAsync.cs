using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

public class TableModelManagerAsync
{
    public DataSourceInteraction DsInteraction { get; private set; }
    public bool EnableLogging { get; private set; }
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTableModel { get; private set; }

    public TableModelManagerAsync(DataSourceInteraction dsInteraction, bool enableLogging = false)
    {
        DsInteraction = dsInteraction;
        EnableLogging = enableLogging;
    }

    private async Task CycleThroughDataInputAsync(Func<TableModel, int, Task> callback, CancellationToken cancellationToken = default)
    {
        TableModeler tm = new TableModeler(EnableLogging);

        // 1. Await input preparation (e.g., downloading or opening a stream)
        await DsInteraction.EnsureInputAsync(cancellationToken).ConfigureAwait(false);

        int cnt = 0;
        // 2. Iterate asynchronously over lines using await foreach
        await foreach (var line in DsInteraction.EnumeratorAsync(DsInteraction.Input).ConfigureAwait(false))
        {
            cancellationToken.ThrowIfCancellationRequested();
            cnt++;

            /*  The default JsonTextReader and JObject.Parse() have 2 settings to understand...
             *  1. DateParseHandling = DateParseHandling.DateTime:
             *     Automatically converts ISO-formatted strings (like "2026-12-12T04:30:00Z") 
             *     into DateTime values instead of keeping them as string.
             *  2. FloatParseHandling = FloatParseHandling.Double: 
             *     Parses all floating-point numbers as 64-bit double values rather than decimal, 
             *     which can lose precision on high-precision numbers.
             *     
             *  Add this if you don't want the defaults.
             *   {
             *       DateParseHandling = DateParseHandling.None,     // Keeps date strings as raw strings
             *       FloatParseHandling = FloatParseHandling.Decimal // Preserves exact decimal precision
             *   };
            */

            using var stringReader = new StringReader(line);
            using var jsonReader = new JsonTextReader(stringReader);
            JObject jsonObject = await JObject.LoadAsync(jsonReader, cancellationToken);

            if (jsonObject != null)
            {
                try
                {
                    var model = tm.Parse(jsonObject);
                    if (RootTableModel == null)
                    {
                        RootTableModel = model;
                    }

                    await callback(model, cnt).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    throw new Exception($"Unable to convert row# {cnt} into a table structure.", ex);
                }
            }

            if (cnt % 1000 == 0)
            {
                Console.WriteLine($"Processed {cnt} lines of unknown amount");
            }
        }
    }

    public async Task LoadStructureAsync(CancellationToken cancellationToken = default)
    {
        // AbsorbModelStructure is synchronous, so return Task.CompletedTask
        Func<TableModel, int, Task> enumerateAction = (model, cnt) =>
        {
            RootTableModel.AbsorbModelStructure(model, cnt);
            return Task.CompletedTask;
        };

        await CycleThroughDataInputAsync(enumerateAction, cancellationToken).ConfigureAwait(false);
    }

    // Overload 1: Accepts an async persister callback (recommended if persisting to DB/file asynchronously)
    public async Task LoadDataAsync(Func<TableModel, int, Task> persisterCallback, CancellationToken cancellationToken = default)
    {
        Func<TableModel, int, Task> enumerateAction = (model, cnt) =>
            IntermediateCallbackAsync(model, cnt, persisterCallback);

        await CycleThroughDataInputAsync(enumerateAction, cancellationToken).ConfigureAwait(false);
    }

    // Overload 2: Keeps compatibility if your persister callback is still synchronous
    public Task LoadDataAsync(Action<TableModel, int> persisterCallback, CancellationToken cancellationToken = default)
    {
        return LoadDataAsync((model, cnt) =>
        {
            persisterCallback(model, cnt);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    private async Task IntermediateCallbackAsync(TableModel model, int dataRowCount, Func<TableModel, int, Task> persisterCallback)
    {
        RootTableModel.OverwriteRowData(model, dataRowCount);
        await persisterCallback(model, dataRowCount).ConfigureAwait(false);
    }
}

