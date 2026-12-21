//
// BinaryXmlReader.cs
//
// Author:
//   Damian Suess
//   Lluis Sanchez Gual
//
// Copyright (C) 2026 Xeno Innovations, Inc (https://www.xenoinnovations.com)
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

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Lite.Addins.Serialization;

internal class BinaryXmlReader
{
  internal const byte TagBeginElement = 1;
  internal const byte TagEndElement = 2;
  internal const byte TagEndOfFile = 0;
  internal const byte TagObject = 5;
  internal const byte TagObjectArray = 6;
  internal const byte TagObjectDictionary = 7;
  internal const byte TagObjectNull = 8;
  internal const byte TagValue = 4;

  private const int IndSize = 2;

  private object _contextData;
  private string _currentName;
  private byte _currentType;
  private bool _ignoreDesc;
  private BinaryReader _reader;
  private List<string> _stringTable = new List<string>();
  private BinaryXmlTypeMap _typeMap;

  public BinaryXmlReader(Stream stream, BinaryXmlTypeMap typeMap)
  {
    _reader = new BinaryReader(stream);
    _typeMap = typeMap;
    ReadNext();
  }

  public object ContextData { get => _contextData; set => _contextData = value; }

  public bool EndOfElement => _currentType == TagEndElement || _currentType == TagEndOfFile;

  // Returns 'true' if description data must be ignored when reading the contents of a file
  public bool IgnoreDescriptionData { get => _ignoreDesc; set => _ignoreDesc = value; }

  public bool IsElement => _currentType == TagBeginElement;

  public bool IsValue => _currentType == TagValue;

  public string LocalName => _currentName;

  public BinaryXmlTypeMap TypeMap { get => _typeMap; set => _typeMap = value; }

  public static void DumpFile(string file)
  {
    Console.WriteLine("FILE: " + file);
    using Stream s = File.OpenRead(file);
    BinaryXmlReader r = new(s, new BinaryXmlTypeMap());
    r.Dump(0);
  }

  public void Dump(int ind)
  {
    if (_currentType == TagValue)
    {
      Console.Write(new string(' ', ind) + LocalName + ": ");
      DumpValue(ind);
      Console.WriteLine();
    }
    else if (_currentType == TagBeginElement)
    {
      string name = LocalName;
      Console.WriteLine(new string(' ', ind) + "<" + name + ">");
      DumpElement(ind + IndSize);
      Console.WriteLine(new string(' ', ind) + "</" + name + ">");
    }
  }

  public void DumpElement(int ind)
  {
    ReadNext();
    while (_currentType != TagEndElement)
    {
      Dump(ind + IndSize);
      ReadNext();
    }
  }

  public void ReadBeginElement()
  {
    if (_currentType != TagBeginElement)
      throw new InvalidOperationException("Reader not positioned on an element.");

    ReadNext();
  }

  public bool ReadBooleanValue(string name)
  {
    if (!SkipToValue(name))
      return false;

    return ReadBooleanValue();
  }

  public bool ReadBooleanValue()
  {
    ReadValueType(TypeCode.Boolean);
    bool value = _reader.ReadBoolean();
    ReadNext();
    return value;
  }

  public byte ReadByteValue(string name)
  {
    if (!SkipToValue(name))
      return (byte)0;

    return ReadByteValue();
  }

  public byte ReadByteValue()
  {
    ReadValueType(TypeCode.Byte);
    byte value = _reader.ReadByte();
    ReadNext();
    return value;
  }

  public char ReadCharValue(string name)
  {
    if (!SkipToValue(name))
      return (char)0;
    return ReadCharValue();
  }

  public char ReadCharValue()
  {
    ReadValueType(TypeCode.Char);
    char value = _reader.ReadChar();
    ReadNext();
    return value;
  }

  public DateTime ReadDateTimeValue(string name)
  {
    if (!SkipToValue(name))
      return DateTime.MinValue;
    return ReadDateTimeValue();
  }

  public DateTime ReadDateTimeValue()
  {
    ReadValueType(TypeCode.DateTime);
    DateTime value = new(_reader.ReadInt64());
    ReadNext();
    return value;
  }

  public void ReadEndElement()
  {
    if (_currentType != TagEndElement)
      throw new InvalidOperationException("Reader not positioned on an element.");

    ReadNext();
  }

  public short ReadInt16Value(string name)
  {
    if (!SkipToValue(name))
      return (short)0;

    return ReadInt16Value();
  }

  public short ReadInt16Value()
  {
    ReadValueType(TypeCode.Int16);
    short value = _reader.ReadInt16();
    ReadNext();
    return value;
  }

  public int ReadInt32Value(string name)
  {
    if (!SkipToValue(name))
      return 0;

    return ReadInt32Value();
  }

  public int ReadInt32Value()
  {
    ReadValueType(TypeCode.Int32);
    int value = _reader.ReadInt32();
    ReadNext();
    return value;
  }

  public long ReadInt64Value(string name)
  {
    if (!SkipToValue(name))
      return (long)0;

    return ReadInt64Value();
  }

  public long ReadInt64Value()
  {
    ReadValueType(TypeCode.Int64);
    long value = _reader.ReadInt64();
    ReadNext();
    return value;
  }

  public string ReadStringValue(string name)
  {
    if (!SkipToValue(name))
      return null;

    return ReadStringValue();
  }

  public string ReadStringValue()
  {
    if (_currentType != TagValue)
      throw new InvalidOperationException("Reader not positioned on a value.");

    TypeCode t = (TypeCode)_reader.ReadByte();
    if (t == TypeCode.Empty)
    {
      ReadNext();
      return null;
    }

    if (t != TypeCode.String)
      throw new InvalidOperationException("Invalid value type. Expected String, found " + t);

    string s = ReadString();
    ReadNext();
    return s;
  }

  public object ReadValue(string name)
  {
    if (!SkipToValue(name))
      return null;

    return ReadValue();
  }

  public object ReadValue()
  {
    object res = ReadValueInternal();
    ReadNext();
    return res;
  }

  public object ReadValue(string name, object targetInstance)
  {
    if (!SkipToValue(name))
      return null;

    return ReadValue(targetInstance);
  }

  public object ReadValue(object targetInstance)
  {
    TypeCode t = (TypeCode)_reader.ReadByte();
    if (t == TypeCode.Empty)
    {
      ReadNext();
      return null;
    }

    if (t != TypeCode.Object)
      throw new InvalidOperationException("Invalid value type. Expected Object, found " + t);

    object res = ReadObject(targetInstance);
    ReadNext();
    return res;
  }

  public void Skip()
  {
    if (_currentType == TagValue)
      ReadValue();
    else if (_currentType == TagEndElement)
      ReadNext();
    else if (_currentType == TagBeginElement)
    {
      ReadNext();
      while (!EndOfElement)
        Skip();
      ReadNext();
    }
  }

  private Array CreateArray(TypeCode t, int len)
  {
    return t switch
    {
      TypeCode.Boolean => new bool[len],
      TypeCode.Char => new Char[len],
      TypeCode.SByte => new SByte[len],
      TypeCode.Byte => new Byte[len],
      TypeCode.Int16 => new Int16[len],
      TypeCode.UInt16 => new UInt16[len],
      TypeCode.Int32 => new Int32[len],
      TypeCode.UInt32 => new UInt32[len],
      TypeCode.Int64 => new Int64[len],
      TypeCode.UInt64 => new UInt64[len],
      TypeCode.Single => new Single[len],
      TypeCode.Double => new Double[len],
      TypeCode.DateTime => new DateTime[len],
      TypeCode.String => new String[len],
      TypeCode.Object => new Object[len],
      _ => throw new InvalidOperationException("Unexpected value type: " + t),
    };
  }

  private void DumpValue(int ind)
  {
    TypeCode t = (TypeCode)_reader.ReadByte();
    if (t != TypeCode.Object)
    {
      object ob = ReadValueInternal(t);
      ob ??= "(null)";

      Console.Write(ob);
    }
    else
    {
      byte ot = _reader.ReadByte();
      switch (ot)
      {
        case TagObjectNull:
        {
          Console.Write("(null)");
          break;
        }
        case TagObject:
        {
          string tname = ReadString();
          Console.WriteLine("(" + tname + ")");
          DumpElement(ind + IndSize);
          break;
        }
        case TagObjectArray:
        {
          TypeCode tc = (TypeCode)_reader.ReadByte();
          int len = _reader.ReadInt32();
          Console.WriteLine("(" + tc + "[" + len + "])");
          for (int n = 0; n < len; n++)
          {
            Console.Write(new string(' ', ind + IndSize) + n + ": ");
            DumpValue(ind + IndSize * 2);
            Console.WriteLine();
          }

          break;
        }
        case TagObjectDictionary:
        {
          int len = _reader.ReadInt32();
          Console.WriteLine("(IDictionary)");

          for (int n = 0; n < len; n++)
          {
            Console.Write(new string(' ', ind + IndSize) + "key: ");
            DumpValue(ind + IndSize * 2);
            Console.WriteLine();
            Console.Write(new string(' ', ind + IndSize) + "val: ");
            DumpValue(ind + IndSize * 2);
            Console.WriteLine();
          }

          break;
        }
        default:
          throw new InvalidOperationException("Invalid object tag: " + ot);
      }
    }
  }

  private void ReadNext()
  {
    int b = _reader.BaseStream.ReadByte();
    if (b == -1)
    {
      _currentType = TagEndOfFile;
      return;
    }

    _currentType = (byte)b;
    if (_currentType == TagBeginElement || _currentType == TagValue)
      _currentName = ReadString();
  }

  private object ReadObject(object targetInstance)
  {
    byte ot = _reader.ReadByte();
    if (ot == TagObjectNull)
    {
      return null;
    }
    else if (ot == TagObject)
    {
      string tname = ReadString();
      IBinaryXmlElement ob;
      if (targetInstance != null)
      {
        ob = targetInstance as IBinaryXmlElement
          ?? throw new InvalidOperationException("Target instance has an invalid type. Expected an IBinaryXmlElement implementation.");
      }
      else
      {
        ob = _typeMap.CreateObject(tname);
      }

      ReadNext();
      ob.Read(this);

      while (_currentType != TagEndElement)
        Skip();

      return ob;
    }
    else if (ot == TagObjectArray)
    {
      TypeCode tc = (TypeCode)_reader.ReadByte();
      int len = _reader.ReadInt32();
      if (targetInstance != null)
      {
        IList list = targetInstance as IList;
        if (list == null)
          throw new InvalidOperationException("Target instance has an invalid type. Expected an IList implementation.");
        for (int n = 0; n < len; n++)
          list.Add(ReadValueInternal());
        return list;
      }
      else
      {
        Array obs = CreateArray(tc, len);
        for (int n = 0; n < len; n++)
          obs.SetValue(ReadValueInternal(), n);

        return obs;
      }
    }
    else if (ot == TagObjectDictionary)
    {
      int len = _reader.ReadInt32();
      IDictionary table;
      if (targetInstance != null)
      {
        table = targetInstance as IDictionary
          ?? throw new InvalidOperationException("Target instance has an invalid type. Expected an IDictionary implementation.");
      }
      else
      {
        table = new Hashtable();
      }

      for (int n = 0; n < len; n++)
      {
        object key = ReadValueInternal();
        object val = ReadValueInternal();
        table[key] = val;
      }

      return table;
    }
    else
      throw new InvalidOperationException("Unknown object type tag: " + ot);
  }

  private string ReadString()
  {
    // The first integer means:
    // >=0: string of the specified length
    // -1: null string
    // <-1: a string from the string table

    int len = _reader.ReadInt32();
    if (len == -1)
      return null;

    if (len < -1)
      return _stringTable[-(len + 2)];

    byte[] bytes = new byte[len];
    int n = 0;
    while (n < len)
    {
      int read = _reader.Read(bytes, n, len - n);
      if (read == 0)
        throw new InvalidOperationException("Length too high for string: " + len);

      n += read;
    }

    string s = Encoding.UTF8.GetString(bytes);
    _stringTable.Add(s);
    return s;
  }

  private object ReadValueInternal()
  {
    TypeCode t = (TypeCode)_reader.ReadByte();
    if (t == TypeCode.Empty)
      return null;

    return ReadValueInternal(t);
  }

  private object ReadValueInternal(TypeCode t)
  {
    object res = t switch
    {
      TypeCode.Boolean => _reader.ReadBoolean(),
      TypeCode.Char => _reader.ReadChar(),
      TypeCode.SByte => _reader.ReadSByte(),
      TypeCode.Byte => _reader.ReadByte(),
      TypeCode.Int16 => _reader.ReadInt16(),
      TypeCode.UInt16 => _reader.ReadUInt16(),
      TypeCode.Int32 => _reader.ReadInt32(),
      TypeCode.UInt32 => _reader.ReadUInt32(),
      TypeCode.Int64 => _reader.ReadInt64(),
      TypeCode.UInt64 => _reader.ReadUInt64(),
      TypeCode.Single => _reader.ReadSingle(),
      TypeCode.Double => _reader.ReadDouble(),
      TypeCode.DateTime => new DateTime(_reader.ReadInt64()),
      TypeCode.String => ReadString(),
      TypeCode.Object => ReadObject(null),
      TypeCode.Empty => null,
      _ => throw new InvalidOperationException("Unexpected value type: " + t),
    };

    return res;
  }

  private TypeCode ReadValueType(TypeCode type)
  {
    if (_currentType != TagValue)
      throw new InvalidOperationException("Reader not positioned on a value.");

    TypeCode t = (TypeCode)_reader.ReadByte();
    if (t != type && type != TypeCode.Empty)
      throw new InvalidOperationException("Invalid value type. Expected " + type + ", found " + t);

    return t;
  }

  private bool SkipToValue(string name)
  {
    do
    {
      if ((_currentType == TagBeginElement || _currentType == TagValue) && _currentName == name)
        return true;

      if (EndOfElement)
        return false;

      Skip();
    } while (true);
  }
}
