// Copyright Xeno Innovations, Inc. 2026
// See the LICENSE file in the project root for more information.

namespace Lite.Addins.Serialization;

internal interface IBinaryXmlElement
{
  void Read(BinaryXmlReader reader);

  void Write(BinaryXmlWriter writer);
}
