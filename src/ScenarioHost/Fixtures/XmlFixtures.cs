using System.Xml;

namespace ScenarioHost.Fixtures;

/// <summary>Rooted XmlDocument samples of varying complexity for !wxml / $xml / $xmltree exploration.</summary>
public sealed class XmlFixtures
{
    public XmlDocument SimpleDocument { get; }
    public XmlDocument NestedDocument { get; }
    public string RawSoapLikeString { get; }

    public XmlFixtures()
    {
        SimpleDocument = new XmlDocument();
        SimpleDocument.LoadXml("""
            <order id="1001">
              <customer>Contoso</customer>
              <status>Shipped</status>
            </order>
            """);

        NestedDocument = new XmlDocument();
        NestedDocument.LoadXml("""
            <migration urlid="http://dump-dotnet-tests.local/migration/1.0">
              <component type="Application">
                <displayName>ScenarioHost</displayName>
                <role role="Settings">
                  <detects>
                    <detect>
                      <condition>Helper.DoesObjectExist("Registry","HKLM\Software\ScenarioHost")</condition>
                    </detect>
                  </detects>
                </role>
              </component>
            </migration>
            """);

        RawSoapLikeString = """
            <s:Envelope xmlns:s="http://schemas.xmlsoap.org/soap/envelope/">
              <s:Body>
                <GetOrder xmlns="http://tempuri.org/">
                  <id>1001</id>
                </GetOrder>
              </s:Body>
            </s:Envelope>
            """;
    }
}
