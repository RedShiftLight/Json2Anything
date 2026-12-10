using Json2Sql.Converters;
using System;
using System.Linq;
using System.Text;

namespace Json2Sql.SqlPersister;

public class OraclePersister : SqlPersisterBase
{
    protected override void CreateDdlScript(DbTable mainTable, StringBuilder ddlScript)
    {
        ddlScript.AppendFormat("CREATE TABLE {0}(", mainTable.TableName.Trim().Replace(' ', '_'));
        ddlScript.AppendLine();
        foreach (var fieldData in mainTable.FieldMetaData)
        {
            ddlScript.AppendFormat("\t{0} {1} NULL,", DecideFieldName(fieldData), OracleDataType(fieldData.DataType));
            ddlScript.AppendLine();
        }
        ddlScript.Length -= 3;   //remove last comma and \r\n
        ddlScript.AppendLine();
        ddlScript.Append(')');
        if (mainTable.ChildTables.Count > 0)
        {
            foreach (var table in mainTable.ChildTables)
            {
                ddlScript.AppendLine();
                ddlScript.AppendFormat("------------ Table : \"{0}\" ------------", table.Key);
                ddlScript.AppendLine();
                CreateDdlScript(table.Value, ddlScript);
            }
        }
        ddlScript.AppendLine();
    }

    protected override void CreateInsertScript(DbTable mainTable, StringBuilder tableScript)
    {
        tableScript.AppendFormat("------------ Begin Table \"{0}\" Rows ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        tableScript.AppendLine();

        foreach (var row in mainTable.Rows.TableRows)
        {
            tableScript.AppendFormat("INSERT INTO {0}(", mainTable.TableName.Trim().Replace(' ', '_'));
            foreach (var fieldData in mainTable.FieldMetaData)
            {
                tableScript.AppendFormat("{0},", DecideFieldName(fieldData));
            }
            tableScript.Length -= 1;
            tableScript.Append(')').AppendLine();
            tableScript.Append("\tVALUES(");

            tableScript.AppendFormat("{0},", row.RowId);
            tableScript.AppendFormat("{0},", row.ParentTableRowId);

            var flds = from m in mainTable.FieldMetaData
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
                var val = DecideFieldValue(fld, mainTable.FieldMetaData);
                tableScript.AppendFormat("{1}{0}{1},", val, GetFieldDataTypeDelimit(fld, mainTable.FieldMetaData));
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

    private string OracleDataType(FieldDataType fdt)
    {
        return fdt switch
        {
            FieldDataType.Integer => "NUMBER",
            FieldDataType.Double => "LONG",
            FieldDataType.DateTime => "DATE",
            FieldDataType.String => "VARCHAR2(4000)",
            _ => "VARCHAR2(4000)",
        };
    }

    private string OracleDataDelimit(FieldDataType fdt)
    {
        return fdt switch
        {
            FieldDataType.Integer or FieldDataType.Double or FieldDataType.DateTime => "",
            FieldDataType.String => "'",
            _ => "'",
        };
    }

    private string GetFieldDataTypeDelimit(Field field, FieldMetaData[] fieldMetaData)
    {
        if (field.FieldValue == null) return "";
        var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
        return OracleDataDelimit(fmd.DataType);
    }

    private string DecideFieldValue(Field field, FieldMetaData[] fieldMetaData)
    {
        if (field.FieldValue == null)
            return "null";

        var val = field.FieldValue.ToString();
        var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
        if (val == string.Empty && (fmd.DataType == FieldDataType.Integer || fmd.DataType == FieldDataType.Double))
            val = "0";
        else if (fmd.DataType == FieldDataType.DateTime)
            val = string.Format("TO_DATE('{0}','YYYY-MM-DD HH24:MI:SS')", field.FieldValue);
        else
            val = val.Replace("'", "''");

        return val;
    }

    /// <summary>
    /// The OraclePersister is not automatically wrapping column names inside double quotes.
    /// The other persisters each have a way to wrap a column name to protect it from reserved words.
    /// Oracle supposedly allows using double quotes, but this code isn't doing that.
    /// It might throw an error when executing the sql.
    /// In that case, change the code to wrap the column name inside "" characters and this method may not be needed.
    /// </summary>
    /// <param name="field"></param>
    /// <returns></returns>
    private string DecideFieldName(FieldMetaData field)
    {
        var fldName = field.FieldName.StartsWith('_') ? "C" + field.FieldName : field.FieldName;
        fldName = field.FieldName.ToUpper() == "DATE" ? "C" + fldName : fldName;
        return fldName.Trim().Replace(' ', '_');
    }
}