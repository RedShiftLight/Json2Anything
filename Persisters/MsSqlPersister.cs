using Json2Anything.Tools;
using System.Linq;
using System.Text;

namespace Json2Anything.Persisters;

public class MsSqlPersister : PersisterBase
{
    public override StringBuilder MakeStructureOutput(TableModel mainTable, int textBlockCount)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"------------ Table Definition: \"{mainTable.TableName}\" ------------");
        sb.AppendLine();
        sb.AppendFormat("IF NOT EXISTS(select * from sysobjects where name = '{0}' and xtype = 'U')", mainTable.TableName);
        sb.AppendLine();
        sb.AppendFormat("\tCREATE TABLE [{0}](", mainTable.TableName);
        sb.AppendLine();
        foreach (var fieldData in mainTable.Columns)
        {

            if (fieldData.FieldName == TableModel.ID)
                sb.AppendFormat("\t\t[{0}] {1} PRIMARY KEY,", fieldData.FieldName, SqlDataType(fieldData.DataType));
            else if (fieldData.IsIdentityField)
                sb.AppendFormat("\t\t[{0}] {1} NOT NULL,", fieldData.FieldName, SqlDataType(fieldData.DataType));
            else
                sb.AppendFormat("\t\t[{0}] {1} NULL,", fieldData.FieldName, SqlDataType(fieldData.DataType));

            sb.AppendLine();
        }
        sb.Length -= 3;   //remove last comma and \r\n
        sb.AppendLine();
        sb.AppendLine("\t);");

        return sb;
    }

    public override StringBuilder MakeContentOutput(TableModel mainTable, int textBlockCount)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendFormat("------------ Table Data: \"{0}\" - Rows: ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        sb.AppendLine();

        foreach (var row in mainTable.Rows.TableRows)
        {
            sb.AppendFormat("INSERT INTO [{0}](", mainTable.TableName);
            foreach (var fieldData in mainTable.Columns)
            {
                sb.AppendFormat("[{0}],", fieldData.FieldName);
            }
            sb.Length -= 1;
            sb.Append(')').AppendLine();
            sb.Append("\tVALUES(");

            sb.AppendFormat("{0},", row.RowId);
            sb.AppendFormat("{0},", row.ParentTableRow?.RowId ?? 0);

            //left join with matadata to make all fields available for insert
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
                var val = DecideFieldValue(
                    new Field(field.FieldName, field.FieldValue), mainTable.Columns);

                sb.AppendFormat("{1}{0}{1},", val, GetFieldDataTypeDelimit(
                    new Field(field.FieldName, field.FieldValue), mainTable.Columns));
            }
            sb.Length -= 1;   //remove last comma
            sb.Append(')').AppendLine();
        }
        sb.AppendFormat("------------ End Table: \"{0}\" - Rows: ({1}) ------------", mainTable.TableName, mainTable.Rows.RowCount);
        sb.AppendLine().AppendLine();

        return sb;
    }

    private string SqlDataType(JsonFieldDataType fdt)
    {
        return fdt switch
        {
            JsonFieldDataType.Integer => "int",
            JsonFieldDataType.Double => "real",
            JsonFieldDataType.DateTime => "datetime",
            JsonFieldDataType.String => "varchar(max)",
            _ => "varchar(max)",
        };
    }

    private string SqlDataDelimit(JsonFieldDataType fdt)
    {
        return fdt switch
        {
            JsonFieldDataType.Integer or JsonFieldDataType.Double => "",
            JsonFieldDataType.DateTime or JsonFieldDataType.String => "'",
            _ => "'",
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
        if (val == string.Empty &&
            (fmd.DataType == JsonFieldDataType.Integer || fmd.DataType == JsonFieldDataType.Double))
            val = "0";
        else
            val = val.Replace("'", "''");

        return val;
    }
}
