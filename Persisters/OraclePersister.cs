using Json2Anything.Tools;
using System.Linq;
using System.Text;

namespace Json2Anything.Persisters;

public class OraclePersister : PersisterBase
{
    public override StringBuilder MakeStructureOutput(TableModel mainTable, int textBlockCount)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendFormat("------------ Table Definiton: \"{0}\" ------------", mainTable.TableName);
        sb.AppendLine();
        sb.AppendFormat("CREATE TABLE {0}(", mainTable.TableName.Trim().Replace(' ', '_'));
        sb.AppendLine();
        foreach (var fieldData in mainTable.Columns)
        {
            if (fieldData.FieldName == TableModel.ID)
                sb.AppendFormat("\t{0} {1} PRIMARY KEY,", DecideFieldName(fieldData), OracleDataType(fieldData.DataType));
            else if (fieldData.IsIdentityField)
                sb.AppendFormat("\t{0} {1} NOT NULL,", DecideFieldName(fieldData), OracleDataType(fieldData.DataType));
            else
                sb.AppendFormat("\t{0} {1} NULL,", DecideFieldName(fieldData), OracleDataType(fieldData.DataType));
            sb.AppendFormat("\t{0} {1} NULL,", DecideFieldName(fieldData), OracleDataType(fieldData.DataType));
            sb.AppendLine();
        }
        sb.Length -= 3;   //remove last comma and \r\n
        sb.AppendLine();
        sb.AppendLine(");");

        return sb;
    }

    public override StringBuilder MakeContentOutput(TableModel mainTable, int textBlockCount)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendFormat("------------ Table Data: \"{0}\" - Rows: ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        sb.AppendLine();

        foreach (var row in mainTable.Rows.TableRows)
        {
            sb.AppendFormat("INSERT INTO {0}(", mainTable.TableName.Trim().Replace(' ', '_'));
            foreach (var fieldData in mainTable.Columns)
            {
                sb.AppendFormat("{0},", DecideFieldName(fieldData));
            }
            sb.Length -= 1;
            sb.Append(')').AppendLine();
            sb.Append("\tVALUES(");

            sb.AppendFormat("{0},", row.RowId);
            sb.AppendFormat("{0},", row.ParentTableRow?.RowId ?? 0);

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
                sb.AppendFormat("{1}{0}{1},", val, GetFieldDataTypeDelimit(fld, mainTable.Columns));
            }
            sb.Length -= 1;   //remove last comma
            sb.Append(')').AppendLine();
        }
        sb.AppendFormat("------------ End Table: \"{0}\" - Rows: ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        sb.AppendLine().AppendLine();

        return sb;
    }

    private string OracleDataType(JsonFieldDataType fdt)
    {
        return fdt switch
        {
            JsonFieldDataType.Integer => "NUMBER",
            JsonFieldDataType.Double => "LONG",
            JsonFieldDataType.DateTime => "DATE",
            JsonFieldDataType.String => "VARCHAR2(4000)",
            _ => "VARCHAR2(4000)",
        };
    }

    private string OracleDataDelimit(JsonFieldDataType fdt)
    {
        return fdt switch
        {
            JsonFieldDataType.Integer or JsonFieldDataType.Double or JsonFieldDataType.DateTime => "",
            JsonFieldDataType.String => "'",
            _ => "'",
        };
    }

    private string GetFieldDataTypeDelimit(Field field, TableColumn[] fieldMetaData)
    {
        if (field.FieldValue == null) return "";
        var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
        return OracleDataDelimit(fmd.DataType);
    }

    private string DecideFieldValue(Field field, TableColumn[] fieldMetaData)
    {
        if (field.FieldValue == null)
            return "null";

        var val = field.FieldValue.ToString();
        var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
        if (val == string.Empty && (fmd.DataType == JsonFieldDataType.Integer || fmd.DataType == JsonFieldDataType.Double))
            val = "0";
        else if (fmd.DataType == JsonFieldDataType.DateTime)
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
    /// It does make the column names UPPER CASE as is normal due to Oracle's case sensitivity.
    /// </summary>
    private string DecideFieldName(TableColumn field)
    {
        var fldName = field.FieldName.StartsWith('_') ? "C" + field.FieldName : field.FieldName;
        fldName = field.FieldName.ToUpper() == "DATE" ? "C" + fldName : fldName;
        return fldName.ToUpper().Trim().Replace(' ', '_');
    }
}