//
// AddinHostIndex.cs
//
// Author:
//   Lluis Sanchez Gual
//
// Copyright (C) 2007 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
//
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

using System.Collections;
using System.Collections.Generic;
using System.IO;
using Lite.Addins.Serialization;

namespace Lite.Addins.Database
{
  internal class AddinHostIndex : IBinaryXmlElement
  {
    private static BinaryXmlTypeMap _typeMap = new BinaryXmlTypeMap(typeof(AddinHostIndex));

    private Dictionary<string, string> _index;

    public AddinHostIndex()
    {
      _index = new Dictionary<string, string>();
    }

    public AddinHostIndex(ImmutableAddinHostIndex immutableIndex)
    {
      this._index = immutableIndex.ToDictionary();
    }

    public static AddinHostIndex Read(FileDatabase fileDatabase, string file)
    {
      return (AddinHostIndex)fileDatabase.ReadObject(file, _typeMap);
    }

    public static ImmutableAddinHostIndex ReadAsImmutable(FileDatabase fileDatabase, string file)
    {
      var hostIndex = (AddinHostIndex)fileDatabase.ReadObject(file, _typeMap);
      return new ImmutableAddinHostIndex(hostIndex._index);
    }

    public bool GetAddinForAssembly(string assemblyLocation, out string addinId, out string addinLocation, out string domain)
    {
      return LookupAddinForAssembly(_index, assemblyLocation, out addinId, out addinLocation, out domain);
    }

    public void RegisterAssembly(string assemblyLocation, string addinId, string addinLocation, string domain)
    {
      assemblyLocation = NormalizeFileName(assemblyLocation);
      _index[Path.GetFullPath(assemblyLocation)] = addinId + " " + addinLocation + " " + domain;
    }

    public void RemoveHostData(string addinId, string addinLocation)
    {
      ArrayList toDelete = [];
      string loc = addinId + " " + Path.GetFullPath(addinLocation) + " ";

      foreach (var e in _index)
      {
        if (((string)e.Value).StartsWith(loc))
          toDelete.Add(e.Key);
      }

      foreach (string s in toDelete)
        _index.Remove(s);
    }

    public ImmutableAddinHostIndex ToImmutableAddinHostIndex()
    {
      return new ImmutableAddinHostIndex(new Dictionary<string, string>(_index));
    }

    public void Write(FileDatabase fileDatabase, string file)
    {
      fileDatabase.WriteObject(file, this, _typeMap);
    }

    void IBinaryXmlElement.Read(BinaryXmlReader reader)
    {
      reader.ReadValue("index", _index);
    }

    void IBinaryXmlElement.Write(BinaryXmlWriter writer)
    {
      writer.WriteValue("index", _index);
    }

    internal static bool LookupAddinForAssembly(Dictionary<string, string> index, string assemblyLocation, out string addinId, out string addinLocation, out string domain)
    {
      assemblyLocation = NormalizeFileName(assemblyLocation);
      if (!index.TryGetValue(Path.GetFullPath(assemblyLocation), out var s))
      {
        addinId = null;
        addinLocation = null;
        domain = null;
        return false;
      }
      else
      {
        int i = s.IndexOf(' ');
        int j = s.LastIndexOf(' ');

        addinId = s.Substring(0, i);
        addinLocation = s.Substring(i + 1, j - i - 1);
        domain = s.Substring(j + 1);

        return true;
      }
    }

    internal static string NormalizeFileName(string name)
    {
      if (Util.IsWindows)
        return name.ToLower();
      else
        return name;
    }
  }

  internal class ImmutableAddinHostIndex
  {
    private readonly Dictionary<string, string> _index;

    public ImmutableAddinHostIndex() : this([])
    {
    }

    public ImmutableAddinHostIndex(Dictionary<string, string> index) =>
      _index = index;

    public bool GetAddinForAssembly(string assemblyLocation, out string addinId, out string addinLocation, out string domain)
    {
      return AddinHostIndex.LookupAddinForAssembly(_index, assemblyLocation, out addinId, out addinLocation, out domain);
    }

    public Dictionary<string, string> ToDictionary()
    {
      return new Dictionary<string, string>(_index);
    }
  }
}
