using System;
using System.Linq;
using System.Text;

namespace Json2Anything.Persisters;

public class SqlitePersister : SqlPersisterBase
{
    protected override void CreateDdlScript(TableModel mainTable, StringBuilder ddlScript)
    {
        MakeCreateTableStatements(mainTable, ddlScript);
        ddlScript.AppendLine();
        ddlScript.AppendLine();
        
        //Sqlite automatically makes a unique index if a Primary Key is defined.
        //MakeIndexStatements(mainTable, ddlScript);
    }

    private void MakeCreateTableStatements(TableModel mainTable, StringBuilder ddlScript)
    {
        ddlScript.AppendFormat("------------ Table Create: \"{0}\" ------------", mainTable.TableName);
        ddlScript.AppendLine();
        ddlScript.AppendFormat("CREATE TABLE IF NOT EXISTS [{0}](", mainTable.TableName);
        ddlScript.AppendLine();
        foreach (var fieldData in mainTable.Columns)
        {
            if (fieldData.FieldName == TableModel.ID)
                ddlScript.AppendFormat("\t[{0}] {1} PRIMARY KEY,", fieldData.FieldName, SqlDataType(fieldData.DataType));
            else if (fieldData.IsIdentityField)
                ddlScript.AppendFormat("\t[{0}] {1} NOT NULL,", fieldData.FieldName, SqlDataType(fieldData.DataType));
            else
                ddlScript.AppendFormat("\t[{0}] {1} NULL,", fieldData.FieldName, SqlDataType(fieldData.DataType));
            
            ddlScript.AppendLine();
        }
        ddlScript.Length -= 3;   //remove last comma and \r\n
        ddlScript.AppendLine();
        ddlScript.AppendLine(");");

        if (mainTable.ChildTables.Count > 0)
        {
            foreach (var childTable in mainTable.ChildTables)
            {
                MakeCreateTableStatements(childTable.Value, ddlScript);
            }
        }
    }

    private static void MakeIndexStatements(TableModel mainTable, StringBuilder ddlScript)
    {
        ddlScript.AppendFormat("------------ Table Index: \"{0}\" ------------", mainTable.TableName);
        ddlScript.AppendLine(); 
        ddlScript.AppendFormat("CREATE INDEX IF NOT EXISTS [idx_{0}{1}] ON [{0}]({1});",
            mainTable.TableName, TableModel.ID);
        ddlScript.AppendLine();

        if (mainTable.ChildTables.Count > 0)
        {
            foreach (var childTable in mainTable.ChildTables)
            {
                MakeIndexStatements(childTable.Value, ddlScript);
            }
        }
    }

    protected override void CreateInsertScript(TableModel mainTable, StringBuilder tableScript)
    {
        tableScript.AppendFormat("------------ Begin Table \"{0}\" Rows ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        tableScript.AppendLine();

        foreach (var row in mainTable.Rows.TableRows)
        {
            tableScript.AppendFormat("INSERT INTO [{0}](", mainTable.TableName);
            foreach (var fieldData in mainTable.Columns)
            {
                tableScript.AppendFormat("[{0}],", fieldData.FieldName);
            }
            tableScript.Length -= 1;
            tableScript.Append(')').AppendLine();
            tableScript.Append("\tVALUES(");

            tableScript.AppendFormat("{0},", row.RowId);
            tableScript.AppendFormat("{0},", row.ParentTableRowId);

            var flds = from m in mainTable.Columns
                       join r in row.Fields on m.FieldName equals r.FieldName into ps
                       from r in ps.DefaultIfEmpty()
                       where m.IsIdentityField == false
                       select new
                       {
                           FieldName = m.FieldName,
                           DataType = m.DataType,
                           DateCulture = m.DateCulture,
                           FieldValue = r?.FieldValue   //use null propogation
                       };

            foreach (var field in flds)
            {
                var fld = new Field(field.FieldName, field.FieldValue);
                var val = DecideFieldValue(fld, mainTable.Columns);
                tableScript.AppendFormat("{1}{0}{1},", val, GetFieldDataTypeDelimit(fld, mainTable.Columns));
            }
            tableScript.Length -= 1;   //remove last comma
            tableScript.Append(')').AppendLine();
        }
        tableScript.AppendFormat("------------ End Table \"{0}\" Rows ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        tableScript.AppendLine().AppendLine();

        if (mainTable.ChildTables.Count > 0)    //Iterate into child tables
        {
            foreach (var table in mainTable.ChildTables)
            {
                CreateInsertScript(table.Value, tableScript);
            }
        }
    }

    private string SqlDataType(FieldDataType fdt)
    {
        return fdt switch
        {
            FieldDataType.Integer => "INTEGER",
            FieldDataType.Double => "REAL",
            FieldDataType.DateTime or FieldDataType.String => "TEXT",
            _ => "TEXT",
        };
    }

    private string SqlDataDelimit(FieldDataType fdt)
    {
        return fdt switch
        {
            FieldDataType.Integer or FieldDataType.Double => "",
            _ => "'"
        };
    }

    private string GetFieldDataTypeDelimit(Field field, TableColumn[] fieldMetaData)
    {
        if (field.FieldValue == null) return "";
        var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
        return SqlDataDelimit(fmd.DataType);
    }

    private string DecideFieldValue(Field field, TableColumn[] fieldMetaData)
    {
        if (field.FieldValue == null)
            return "null";

        var val = field.FieldValue.ToString();
        var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
        if (val == string.Empty && (fmd.DataType == FieldDataType.Integer || fmd.DataType == FieldDataType.Double))
            val = "0";
        else
            val = val.Replace("'", "''");

        return val;
    }
}
