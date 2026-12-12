using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Nitrox.Server.Subnautica.Models.Resources.AddressablesTools.Json;

namespace Nitrox.Server.Subnautica.Models.Resources.AddressablesTools.Catalog;

public class ContentCatalogData
{
    public Dictionary<object, List<ResourceLocation>> Resources { get; set; }

    private void Read(Json.ContentCatalogData data)
    {
        List<Bucket> buckets;

        MemoryStream bucketStream = new(Convert.FromBase64String(data.BucketDataString));
        using (BinaryReader bucketReader = new(bucketStream))
        {
            int bucketCount = bucketReader.ReadInt32();
            buckets = new List<Bucket>(bucketCount);

            for (int i = 0; i < bucketCount; i++)
            {
                int offset = bucketReader.ReadInt32();

                int entryCount = bucketReader.ReadInt32();
                int[] entries = new int[entryCount];
                for (int j = 0; j < entryCount; j++)
                {
                    entries[j] = bucketReader.ReadInt32();
                }

                buckets.Add(new Bucket(offset, entries));
            }
        }

        List<object> keys;

        MemoryStream keyDataStream = new(Convert.FromBase64String(data.KeyDataString));
        using (BinaryReader keyReader = new(keyDataStream))
        {
            int keyCount = keyReader.ReadInt32();
            keys = new List<object>(keyCount);

            for (int i = 0; i < keyCount; i++)
            {
                keyDataStream.Position = buckets[i].offset;
                keys.Add(SerializedObjectDecoder.Decode(keyReader));
            }
        }

        List<ResourceLocation> locations;

        MemoryStream entryDataStream = new(Convert.FromBase64String(data.EntryDataString));
        MemoryStream extraDataStream = new(Convert.FromBase64String(data.ExtraDataString));
        using (BinaryReader entryReader = new(entryDataStream))
        using (BinaryReader extraReader = new(extraDataStream))
        {
            int entryCount = entryReader.ReadInt32();
            locations = new List<ResourceLocation>(entryCount);

            for (int i = 0; i < entryCount; i++)
            {
                int internalIdIndex = entryReader.ReadInt32();
                int providerIndex = entryReader.ReadInt32();
                int dependencyKeyIndex = entryReader.ReadInt32();
                int depHash = entryReader.ReadInt32();
                int dataIndex = entryReader.ReadInt32();
                int primaryKeyIndex = entryReader.ReadInt32();
                int resourceTypeIndex = entryReader.ReadInt32();

                string internalId = data.InternalIds[internalIdIndex];

                string providerId = data.ProviderIds[providerIndex];

                object dependencyKey = null;
                if (dependencyKeyIndex >= 0)
                {
                    dependencyKey = keys[dependencyKeyIndex];
                }

                object objData = null;
                if (dataIndex >= 0)
                {
                    extraDataStream.Position = dataIndex;
                    objData = SerializedObjectDecoder.Decode(extraReader);
                }

                object primaryKey = keys[primaryKeyIndex];
                SerializedTypeJson resourceType = data.ResourceTypes[resourceTypeIndex];

                locations.Add(new ResourceLocation(internalId, providerId, dependencyKey, objData, depHash, primaryKey, resourceType));
            }
        }

        Resources = new Dictionary<object, List<ResourceLocation>>(buckets.Count);
        for (int i = 0; i < buckets.Count; i++)
        {
            int[] bucketEntries = buckets[i].entries;
            List<ResourceLocation> locs = new(bucketEntries.Length);
            foreach (int entry in bucketEntries)
            {
                locs.Add(locations[entry]);
            }
            Resources[keys[i]] = locs;
        }
    }

    private struct Bucket
    {
        public int offset;
        public int[] entries;

        public Bucket(int offset, int[] entries)
        {
            this.offset = offset;
            this.entries = entries;
        }
    }
    
    public static ContentCatalogData FromJson(string data)
    {
        Json.ContentCatalogData jsonObj = JsonConvert.DeserializeObject<Json.ContentCatalogData>(data);
        ContentCatalogData ccd = new();
        ccd.Read(jsonObj);
        return ccd;
    }

    /// <summary>
    ///     Reads a catalog.json file which is either JSON (Subnautica) or the binary catalog of Below Zero, despite its file extension.
    /// </summary>
    public static ContentCatalogData FromFile(string catalogPath)
    {
        byte[] data = File.ReadAllBytes(catalogPath);
        int firstChar = 0;
        while (firstChar < data.Length && (char.IsWhiteSpace((char)data[firstChar]) || data[firstChar] == 0xEF || data[firstChar] == 0xBB || data[firstChar] == 0xBF))
        {
            firstChar++;
        }
        if (firstChar < data.Length && data[firstChar] == '{')
        {
            return FromJson(System.Text.Encoding.UTF8.GetString(data));
        }
        return FromBinary(data);
    }

    /// <summary>
    ///     Below Zero's binary catalog, see ContentCatalogData.Deserialize(BinaryReader) in its Unity.Addressables.dll.
    ///     The binary key, bucket, entry and extra data are converted to the JSON representation (see ContentCatalogData.ConvertFromBinaryToJson).
    /// </summary>
    public static ContentCatalogData FromBinary(byte[] data)
    {
        using BinaryReader reader = new(new MemoryStream(data));

        static T[] ReadArray<T>(BinaryReader reader, Func<BinaryReader, T> readItem)
        {
            int count = reader.ReadInt32();
            T[] items = new T[count];
            for (int i = 0; i < count; i++)
            {
                items[i] = readItem(reader);
            }
            return items;
        }

        static SerializedTypeJson ReadSerializedType(BinaryReader reader) => new() { AssemblyName = reader.ReadString(), ClassName = reader.ReadString() };

        static ObjectInitializationDataJson ReadObjectInitializationData(BinaryReader reader) => new() { Id = reader.ReadString(), ObjectType = ReadSerializedType(reader), Data = reader.ReadString() };

        Json.ContentCatalogData catalog = new()
        {
            LocatorId = reader.ReadString(),
            InstanceProviderData = ReadObjectInitializationData(reader),
            SceneProviderData = ReadObjectInitializationData(reader),
            ResourceProviderData = ReadArray(reader, ReadObjectInitializationData),
            ProviderIds = ReadArray(reader, r => r.ReadString()),
            InternalIds = ReadArray(reader, r => r.ReadString())
        };
        byte[] keyData = ReadArray(reader, r => r.ReadByte());

        // Buckets are stored as (dataOffset, entries[]) and the JSON form is the same layout as raw bytes
        using MemoryStream bucketData = new();
        using (BinaryWriter bucketWriter = new(bucketData))
        {
            int bucketCount = reader.ReadInt32();
            bucketWriter.Write(bucketCount);
            for (int i = 0; i < bucketCount; i++)
            {
                bucketWriter.Write(reader.ReadInt32());
                int[] entries = ReadArray(reader, r => r.ReadInt32());
                bucketWriter.Write(entries.Length);
                foreach (int entry in entries)
                {
                    bucketWriter.Write(entry);
                }
            }
        }

        byte[] entryData = ReadArray(reader, r => r.ReadByte());
        byte[] extraData = ReadArray(reader, r => r.ReadByte());
        catalog.ResourceTypes = ReadArray(reader, ReadSerializedType);

        catalog.KeyDataString = Convert.ToBase64String(keyData);
        catalog.BucketDataString = Convert.ToBase64String(bucketData.ToArray());
        catalog.EntryDataString = Convert.ToBase64String(entryData);
        catalog.ExtraDataString = Convert.ToBase64String(extraData);

        ContentCatalogData ccd = new();
        ccd.Read(catalog);
        return ccd;
    }
}
