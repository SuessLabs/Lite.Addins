//
// AddinAttribute.cs
//
// Author:
//  Damian Suess
//  Lluis Sanchez Gual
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
using Lite.Addins.Description;

namespace Lite.Addins;

/// <summary>
/// Marks an assembly as being an add-in.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly)]
public class AddinAttribute : Attribute
{
  private string _category;
  private string _compatVersion;
  private bool _enabledByDefault = true;
  private AddinFlags _flags;
  private string _id;
  private string _ns;
  private string _url;
  private string _version;

  /// <summary>Initializes an add-in marker attribute.</summary>
  public AddinAttribute()
  {
  }

  /// <summary>Initializes an add-in marker attribute.</summary>
  /// <param name="id">Identifier of the add-in.</param>
  public AddinAttribute(string id)
  {
    _id = id;
  }

  /// <summary>Initializes an add-in marker attribute.</summary>
  /// <param name="id">Identifier of the add-in.</param>
  /// <param name="version">Version of the add-in.</param>
  public AddinAttribute(string id, string version)
  {
    _id = id;
    _version = version;
  }

  /// <summary>Category of the add-in.</summary>
  public string Category { get => _category ?? string.Empty; set => _category = value; }

  /// <summary>Version of the add-in with which this add-in is backwards compatible.</summary>
  public string CompatVersion { get => _compatVersion ?? string.Empty; set => _compatVersion = value; }

  /// <summary>When set to True, the add-in will be automatically enabled after installing. It's True by default.</summary>
  public bool EnabledByDefault { get => _enabledByDefault; set => _enabledByDefault = value; }

  /// <summary>Add-in flags.</summary>
  public AddinFlags Flags { get => _flags; set => _flags = value; }

  /// <summary>Identifier of the add-in.</summary>
  public string Id { get => _id ?? string.Empty; set => _id = value; }

  /// <summary>Namespace of the add-in. </summary>
  public string Namespace { get => _ns ?? string.Empty; set => _ns = value; }

  /// <summary>Url to a web page with more information about the add-in.</summary>
  public string Url { get => _url ?? string.Empty; set => _url = value; }

  /// <summary>Version of the add-in.</summary>
  public string Version { get => _version ?? string.Empty; set => _version = value; }
}
