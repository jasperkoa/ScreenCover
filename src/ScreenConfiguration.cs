using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

[DataContract]
internal sealed class ScreenConfiguration
{
    private const string FileName = "screen.json";

    [DataMember(Name = "mode", IsRequired = true)]
    public string Mode { get; set; }

    [DataMember(Name = "imagePath")]
    public string ImagePath { get; set; }

    [DataMember(Name = "codexShowDetails", EmitDefaultValue = false)]
    public bool CodexShowDetails { get; set; }

    public static ScreenConfiguration Load(string directory)
    {
        string json;
        try
        {
            json = File.ReadAllText(Path.Combine(directory, FileName));
        }
        catch (FileNotFoundException)
        {
            return new ScreenConfiguration { Mode = "clock" };
        }

        using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
        {
            var serializer = new DataContractJsonSerializer(typeof(ScreenConfiguration));
            var configuration = (ScreenConfiguration)serializer.ReadObject(stream);
            if (configuration == null)
                throw new InvalidDataException("screen.json must contain a configuration object.");

            return configuration;
        }
    }

    public void Save(string directory)
    {
        string path = Path.Combine(directory, FileName);
        string temp = Path.Combine(directory, ".screen-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew))
            {
                var serializer = new DataContractJsonSerializer(typeof(ScreenConfiguration));
                serializer.WriteObject(stream, this);
            }

            if (File.Exists(path))
                File.Replace(temp, path, null);
            else
                File.Move(temp, path);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
