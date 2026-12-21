// Copyright Xeno Innovations, Inc. 2026
// See the LICENSE file in the project root for more information.

using System;
using System.Collections;
using System.IO;
using System.Text;

namespace Lite.Addins.Serialization;

internal class BinaryXmlWriter
{
  private readonly Hashtable _stringTable = [];
  private readonly BinaryXmlTypeMap _typeMap;
  private readonly BinaryWriter _writer;

  public BinaryXmlWriter(Stream stream, BinaryXmlTypeMap typeMap)
  {
    _typeMap = typeMap;
    _writer = new BinaryWriter(stream);
  }

  public void WriteBeginElement(string name)
  {
    _writer.Write(BinaryXmlReader.TagBeginElement);
    WriteString(name);
  }

  public void WriteEndElement()
  {
    _writer.Write(BinaryXmlReader.TagEndElement);
  }

  public void WriteValue(string name, bool b)
  {
    WriteValueHeader(name, TypeCode.Boolean);
    _writer.Write(b);
  }

  public void WriteValue(string name, string s)
  {
    WriteValueHeader(name, TypeCode.String);
    WriteString(s);
  }

  public void WriteValue(string name, char value)
  {
    WriteValueHeader(name, TypeCode.Char);
    _writer.Write(value);
  }

  public void WriteValue(string name, byte value)
  {
    WriteValueHeader(name, TypeCode.Byte);
    _writer.Write(value);
  }

  public void WriteValue(string name, short value)
  {
    WriteValueHeader(name, TypeCode.Int16);
    _writer.Write(value);
  }

  public void WriteValue(string name, int value)
  {
    WriteValueHeader(name, TypeCode.Int32);
    _writer.Write(value);
  }

  public void WriteValue(string name, long value)
  {
    WriteValueHeader(name, TypeCode.Int64);
    _writer.Write(value);
  }

  public void WriteValue(string name, DateTime value)
  {
    WriteValueHeader(name, TypeCode.DateTime);
    _writer.Write(value.Ticks);
  }

  public void WriteValue(string name, object ob)
  {
    TypeCode t = ob != null ? Type.GetTypeCode(ob.GetType()) : TypeCode.Empty;
    WriteValueHeader(name, t);

    if (t != TypeCode.Empty)
      WriteValue(ob, t);
  }

  public void WriteValue(string name, IBinaryXmlElement ob)
  {
    if (ob == null)
      WriteValueHeader(name, TypeCode.Empty);
    else
    {
      WriteValueHeader(name, TypeCode.Object);
      WriteObject(ob);
    }
  }

  private void WriteObject(object ob)
  {
    if (ob == null)
      _writer.Write(BinaryXmlReader.TagObjectNull);
    else
    {
      if (ob is IBinaryXmlElement elem)
      {
        _writer.Write(BinaryXmlReader.TagObject);
        WriteString(_typeMap.GetTypeName(elem));
        elem.Write(this);
        WriteEndElement();
      }
      else if (ob is IDictionary)
      {
        IDictionary dict = (IDictionary)ob;
        _writer.Write(BinaryXmlReader.TagObjectDictionary);
        _writer.Write(dict.Count);
        foreach (DictionaryEntry e in dict)
        {
          WriteValue(e.Key);
          WriteValue(e.Value);
        }
      }
      else if (ob is ICollection col)
      {
        _writer.Write(BinaryXmlReader.TagObjectArray);

        if (ob is Array)
          _writer.Write((byte)Type.GetTypeCode(ob.GetType().GetElementType()));
        else
          _writer.Write((byte)TypeCode.Object);

        _writer.Write(col.Count);

        foreach (object e in col)
        {
          WriteValue(e);
        }
      }
      else
        throw new InvalidOperationException("Invalid object type: " + ob.GetType());
    }
  }

  private void WriteString(string s)
  {
    if (s == null)
      _writer.Write(-1);
    else
    {
      object ind = _stringTable[s];
      if (ind == null)
      {
        _stringTable.Add(s, _stringTable.Count);
        byte[] bytes = Encoding.UTF8.GetBytes(s);
        _writer.Write(bytes.Length);
        _writer.Write(bytes);
      }
      else
      {
        // +2 because -1 is reserved for null, and 0 is considered positive
        _writer.Write(-((int)ind + 2));
      }
    }
  }

  private void WriteValue(object ob)
  {
    if (ob == null)
      _writer.Write((byte)TypeCode.Empty);
    else
    {
      TypeCode t = Type.GetTypeCode(ob.GetType());
      _writer.Write((byte)t);
      WriteValue(ob, t);
    }
  }

  private void WriteValue(object ob, TypeCode t)
  {
    switch (t)
    {
      case TypeCode.Boolean: _writer.Write((bool)ob); break;
      case TypeCode.Char: _writer.Write((char)ob); break;
      case TypeCode.SByte: _writer.Write((sbyte)ob); break;
      case TypeCode.Byte: _writer.Write((byte)ob); break;
      case TypeCode.Int16: _writer.Write((short)ob); break;
      case TypeCode.UInt16: _writer.Write((ushort)ob); break;
      case TypeCode.Int32: _writer.Write((int)ob); break;
      case TypeCode.UInt32: _writer.Write((uint)ob); break;
      case TypeCode.Int64: _writer.Write((long)ob); break;
      case TypeCode.UInt64: _writer.Write((ulong)ob); break;
      case TypeCode.Single: _writer.Write((float)ob); break;
      case TypeCode.Double: _writer.Write((double)ob); break;
      case TypeCode.DateTime: _writer.Write(((DateTime)ob).Ticks); break;
      case TypeCode.String: WriteString((string)ob); break;
      case TypeCode.Object: WriteObject(ob); break;
      default:
        throw new InvalidOperationException("Unexpected value type: " + t);
    }
  }

  private void WriteValueHeader(string name, TypeCode type)
  {
    _writer.Write(BinaryXmlReader.TagValue);
    WriteString(name);
    _writer.Write((byte)type);
  }
}
