using Oproto.Cedar.Generated;
// The build writes the two fragment files that the merge step reads to bin/cedar. Print the Cedar schema.
Console.WriteLine(CedarFragment.SchemaJson);
return 0;
