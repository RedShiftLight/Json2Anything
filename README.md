# Json2Anything
This started as json2sql from mohdnazir. I refactored all of it and updated 
to the latest .net version. The goal was to expose some classes and methods 
to the user so they have more options. I also wanted users to be able to 
expand on the persisters for any kind of output desired.

It is capable of determining the datatype from the values found in the JSON. 
The original project from mohdnazir contained persisters to create SQL 
scripts for a few databases. 

I added a FlatFileParser and persister mostly, to create CSV files, but it  
has the ability to use different leading and trailing encapsulation marks 
around values if desired.

Developers can create their own persisters.

## Current Persisters ##
1. MSSQL
2. MYSQL
3. Oracle
4. SQLite
5. FlatFile (CSV)


## Implementation ##

Written in C# and .net 10. It works in 3 steps.
1. Deserialize the json into a Newtonsoft JObject (exposed to user).
2. Converts the JObject into a custom relational model (exposed to user).
3. Uses Persisters to convert the JObject into whatever you want.

The Program.cs has sample code to show how to use it. There are a number 
of sample JSON files in a folder as well that I used for testing.
