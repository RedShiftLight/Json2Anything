using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Json2Anything.Tools;

public class TableModelManager
{
    public DataSourceInteraction DsInteraction { get; private set; }
    public bool EnableLogging { get; private set; }
    public JObject RootJsonObject { get; private set; }
    public TableModel RootTableModel { get; private set; }

    public TableModelManager(DataSourceInteraction dsInteraction, bool enableLogging = false)
    {
        DsInteraction = dsInteraction;
        EnableLogging = enableLogging;
    }

    #region Public Synchronous Methods

    public void LoadStructure(CancellationToken cancellationToken = default)
    {
        LoadStructureCoreAsync(isAsync: false, cancellationToken).GetAwaiter().GetResult();
    }

    public void LoadData(Action<TableModel, int> persisterCallback, CancellationToken cancellationToken = default)
    {
        LoadDataCoreAsync((model, cnt) =>
        {
            persisterCallback(model, cnt);
            return Task.CompletedTask;
        }, isAsync: false, cancellationToken).GetAwaiter().GetResult();
    }

    #endregion

    #region Public Asynchronous Methods

    public Task LoadStructureAsync(CancellationToken cancellationToken = default)
    {
        return LoadStructureCoreAsync(isAsync: true, cancellationToken);
    }

    // Overload 1: Accepts an async persister callback
    public Task LoadDataAsync(Func<TableModel, int, Task> persisterCallback, CancellationToken cancellationToken = default)
    {
        return LoadDataCoreAsync(persisterCallback, isAsync: true, cancellationToken);
    }

    // Overload 2: Keeps compatibility if your persister callback is synchronous
    public Task LoadDataAsync(Action<TableModel, int> persisterCallback, CancellationToken cancellationToken = default)
    {
        return LoadDataAsync((model, cnt) =>
        {
            persisterCallback(model, cnt);
            return Task.CompletedTask;
        }, cancellationToken);
    }

    #endregion

    #region Shared Core Implementation

    private Task LoadStructureCoreAsync(bool isAsync, CancellationToken cancellationToken)
    {
        Func<TableModel, int, Task> enumerateAction = (model, cnt) =>
        {
            RootTableModel.AbsorbModelStructure(model, cnt);
            return Task.CompletedTask;
        };

        return CycleThroughDataInputCoreAsync(enumerateAction, isAsync, cancellationToken);
    }

    private Task LoadDataCoreAsync(
        Func<TableModel, int, Task> persisterCallback,
        bool isAsync, CancellationToken cancellationToken)
    {
        Func<TableModel, int, Task> enumerateAction = (model, cnt) =>
            IntermediateCallbackAsync(model, cnt, persisterCallback, isAsync);

        return CycleThroughDataInputCoreAsync(enumerateAction, isAsync, cancellationToken);
    }

    private async Task IntermediateCallbackAsync(
        TableModel model, int dataRowCount,
        Func<TableModel, int, Task> persisterCallback, bool isAsync)
    {
        RootTableModel.OverwriteRowData(model, dataRowCount);

        if (isAsync)
            await persisterCallback(model, dataRowCount).ConfigureAwait(false);
        else
            persisterCallback(model, dataRowCount).GetAwaiter().GetResult();
    }

    private async Task CycleThroughDataInputCoreAsync(
        Func<TableModel, int, Task> callback,
        bool isAsync, CancellationToken cancellationToken)
    {
        TableModeler tm = new TableModeler(EnableLogging);

        if (isAsync)
            await DsInteraction.EnsureInputAsync(cancellationToken).ConfigureAwait(false);
        else
            DsInteraction.EnsureInput();

        int cnt = 0;

        if (isAsync)
        {
            await foreach (var line in DsInteraction.EnumeratorAsync(DsInteraction.Input).WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                cnt++;
                await ProcessLineAsync(line, cnt, tm, callback, isAsync: true, cancellationToken).ConfigureAwait(false);
            }
        }
        else
        {
            foreach (var line in DsInteraction.Enumerator(DsInteraction.Input))
            {
                cancellationToken.ThrowIfCancellationRequested();
                cnt++;
                ProcessLineAsync(line, cnt, tm, callback, isAsync: false, cancellationToken).GetAwaiter().GetResult();
            }
        }
    }

    private async Task ProcessLineAsync(
        string line, int cnt, TableModeler tm, Func<TableModel, int, Task> callback,
        bool isAsync, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(line))
            return;

        using var stringReader = new StringReader(line);
        using var jsonReader = new JsonTextReader(stringReader);

        JObject jsonObject = isAsync
            ? await JObject.LoadAsync(jsonReader, cancellationToken).ConfigureAwait(false)
            : JObject.Load(jsonReader);

        if (jsonObject != null)
        {
            try
            {
                var model = tm.Parse(jsonObject);
                if (RootTableModel == null)
                {
                    RootTableModel = model;
                }

                if (isAsync)
                    await callback(model, cnt).ConfigureAwait(false);
                else
                    callback(model, cnt).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                throw;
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
    #endregion
}
