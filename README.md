# Json2Anything
This started as json2sql from mohdnazir. Little by little, I completely
rewrote every part. The goal was to expose some classes and methods 
to the user so they have more options. I also wanted users to be able to 
expand on the persisters for any kind of output desired.

It is capable of determining the datatype from the values found in the JSON. 
The original project from mohdnazir contained persisters to create SQL 
scripts for a few databases. 

I added a FlatFileParser and persister mostly to create CSV files, but it  
has the ability to use different leading and trailing encapsulation marks 
around values if desired.

Developers can create their own persisters.

## Current Persisters ##
1. MSSQL
2. MYSQL
3. Oracle
4. SQLite
5. FlatFile (CSV)

## WWays to read the input text or file ##
1. Eager loading - Loads the entire file into one string, then deserializes everything in one go.
2. Lazy loading - Deserializes one line at a time. Better for large jsonl files.

## Implementation ##
Written in C# and .net 10. It works in 3 steps.
1. Deserialize the json into a Newtonsoft JObject (exposed to user).
2. Converts the JObject into a custom relational model named TableModel (exposed to user).
3. Uses Persisters to convert the TableModel into whatever you want.

The Program.cs has sample code to show how to use it. There are a number 
of sample JSON files in a folder as well for testing.
