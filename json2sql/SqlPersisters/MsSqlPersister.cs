using Json2Sql.Converters;
using Json2Sql.SqlPersister;
using System;
using System.Linq;
using System.Text;

namespace Json2Sql.SqlPersisters
{
    public class MsSqlPersister : SqlPersisterBase
    {
        protected override void CreateDdlScript(DbTable mainTable, StringBuilder ddlScript)
        {
            ddlScript.AppendFormat("IF NOT EXISTS(select * from sysobjects where name = '{0}' and xtype = 'U')", mainTable.TableName);
            ddlScript.AppendLine();
            ddlScript.AppendFormat("\tCREATE TABLE [{0}](", mainTable.TableName);
            ddlScript.AppendLine();
            foreach (var fieldData in mainTable.FieldMetaData)
            {
                ddlScript.AppendFormat("\t\t[{0}] {1} NULL,", fieldData.FieldName, SqlDataType(fieldData.DataType));
                ddlScript.AppendLine();
            }
            ddlScript.Length -= 3;   //remove last comma and \r\n
            ddlScript.AppendLine();
            ddlScript.Append("\t)");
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
                tableScript.AppendFormat("INSERT INTO [{0}](", mainTable.TableName);
                foreach (var fieldData in mainTable.FieldMetaData)
                {
                    tableScript.AppendFormat("[{0}],", fieldData.FieldName);
                }
                tableScript.Length -= 1;
                tableScript.Append(')').AppendLine();
                tableScript.Append("\tVALUES(");

                tableScript.AppendFormat("{0},", row.RowId);
                tableScript.AppendFormat("{0},", row.ParentTableRowId);
                //left join with matadata to make all fields available for insert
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
                    var val = DecideFieldValue(
                        new Field(field.FieldName, field.FieldValue), mainTable.FieldMetaData);

                    tableScript.AppendFormat("{1}{0}{1},", val, GetFieldDataTypeDelimit(
                        new Field(field.FieldName, field.FieldValue), mainTable.FieldMetaData));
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
                FieldDataType.Integer => "int",
                FieldDataType.Double => "real",
                FieldDataType.DateTime => "datetime",
                FieldDataType.String => "varchar(max)",
                _ => "varchar(max)",
            };
        }

        private string SqlDataDelimit(FieldDataType fdt)
        {
            return fdt switch
            {
                FieldDataType.Integer or FieldDataType.Double => "",
                FieldDataType.DateTime or FieldDataType.String => "'",
                _ => "'",
            };
        }

        private string GetFieldDataTypeDelimit(Field field, FieldMetaData[] fieldMetaData)
        {
            if (field.FieldValue == null) return "";
            var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
            return SqlDataDelimit(fmd.DataType);
        }

        private string DecideFieldValue(Field field, FieldMetaData[] fieldMetaData)
        {
            if (field.FieldValue == null)
                return "null";

            var val = field.FieldValue.ToString();
            var fmd = fieldMetaData.Where(a => a.FieldName == field.FieldName).FirstOrDefault();
            if (val == string.Empty &&
                (fmd.DataType == FieldDataType.Integer || fmd.DataType == FieldDataType.Double))
                val = "0";
            else
                val = val.Replace("'", "''");

            return val;
        }
    }
}
