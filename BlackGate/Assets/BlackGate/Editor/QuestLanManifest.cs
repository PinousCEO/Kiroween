using System.IO;
using System.Xml;
using UnityEditor.Android;

namespace BlackGate.EditorTools
{
    public sealed class QuestLanManifest : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 151;
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            var file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var doc = new XmlDocument();
            doc.Load(file);
            const string android = "http://schemas.android.com/apk/res/android";
            const string permission = "android.permission.CHANGE_WIFI_MULTICAST_STATE";
            foreach (XmlElement child in doc.GetElementsByTagName("uses-permission"))
                if (child.GetAttribute("name", android) == permission) return;
            var element = doc.CreateElement("uses-permission");
            element.SetAttribute("name", android, permission);
            doc.DocumentElement.PrependChild(element);
            doc.Save(file);
        }
    }
}
