# Basic ProjectSystem example

### Hierarchy

Select root node

```cs
IBpsHierarchy h = ...;
IBpsNode root = h.GetRootNodes().First();
```

Get root folder nodes

```cs
IBpsHierarchy h = ...;
IBpsNode root = h.GetRootNodes().First();
IEnumerable<IBpsNode> folders = root.GetChildren()
	.Where(x => x.IdentifiesAs(BpsNodes.Folder));
```

