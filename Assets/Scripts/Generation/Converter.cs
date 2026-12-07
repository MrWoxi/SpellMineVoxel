// =====================================================================
//  VoxImporter.cs
//  Положи файл сюда:  Assets/Editor/VoxImporter.cs
//
//  ПЕРЕД ИСПОЛЬЗОВАНИЕМ:
//    1) Добавь в enum BlockType значение Error (в самый КОНЕЦ списка).
//    2) Дай ему фиолетовый цвет в GetColor():
//           case BlockType.Error: return new Vector4(255, 0, 255, 255);
//       (предполагается, что GetColor() возвращает значения 0..255)
//
//  КАК ПОЛЬЗОВАТЬСЯ:
//    Tools -> Print Block Colors   покажет цвета твоих блоков
//    Tools -> Import VOX           выбрать .vox и место сохранения ассета
// =====================================================================
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// ---------------------------------------------------------------------
//  Данные, которые вытаскиваем из .vox
// ---------------------------------------------------------------------
public class VoxModel
{
    public int SizeX, SizeY, SizeZ;   // оси MagicaVoxel: Z = вверх
    public byte[] Indices;            // 0 = пусто, 1..255 = номер цвета

    public VoxModel(int x, int y, int z)
    {
        SizeX = x; SizeY = y; SizeZ = z;
        Indices = new byte[x * y * z];
    }
}

public class VoxFile
{
    public List<VoxModel> Models = new List<VoxModel>();
    public Color32[] Palette = new Color32[256];   // Palette[i] = цвет с номером i+1
    public bool HasPalette;                         // была ли палитра в файле
}

// ---------------------------------------------------------------------
//  Читатель .vox
// ---------------------------------------------------------------------
public static class VoxReader
{
    public static VoxFile Read(byte[] data)
    {
        using var ms = new MemoryStream(data);
        using var r = new BinaryReader(ms, Encoding.ASCII);

        if (new string(r.ReadChars(4)) != "VOX ")
            throw new Exception("Это не .vox файл");
        r.ReadInt32();                                   // версия формата

        if (new string(r.ReadChars(4)) != "MAIN")
            throw new Exception("Нет чанка MAIN");
        int mainContent = r.ReadInt32();
        r.ReadInt32();                                   // размер вложенных чанков
        ms.Position += mainContent;

        var file = new VoxFile();
        int sx = 0, sy = 0, sz = 0;

        while (ms.Position + 12 <= ms.Length)
        {
            string id = new string(r.ReadChars(4));
            int content = r.ReadInt32();
            int children = r.ReadInt32();
            long next = ms.Position + content + children;

            switch (id)
            {
                case "SIZE":
                    sx = r.ReadInt32(); sy = r.ReadInt32(); sz = r.ReadInt32();
                    break;

                case "XYZI":
                    {
                        int n = r.ReadInt32();
                        var model = new VoxModel(sx, sy, sz);
                        for (int i = 0; i < n; i++)
                        {
                            byte x = r.ReadByte(), y = r.ReadByte(), z = r.ReadByte(), c = r.ReadByte();
                            if (x < sx && y < sy && z < sz)
                                model.Indices[x + y * sx + z * sx * sy] = c;
                        }
                        file.Models.Add(model);
                        break;
                    }

                case "RGBA":
                    for (int i = 0; i < 256; i++)
                        file.Palette[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
                    file.HasPalette = true;
                    break;
            }
            ms.Position = next;                          // прыгаем на следующий чанк
        }
        return file;
    }
}

// ---------------------------------------------------------------------
//  Конвертер и сохранение в ассет
// ---------------------------------------------------------------------
public static class VoxImporter
{
    static int Pack(int r, int g, int b) => (r << 16) | (g << 8) | b;

    // Таблица "цвет -> тип блока", собранная из твоих блоков
    static Dictionary<int, BlockType> BuildColorTable()
    {
        var table = new Dictionary<int, BlockType>();
        foreach (BlockType t in Enum.GetValues(typeof(BlockType)))
        {
            if (t == BlockType.Air || t == BlockType.Error) continue;

            Vector4 c = t.GetColor();                    // ожидаем 0..255
            int key = Pack(Mathf.RoundToInt(c.x), Mathf.RoundToInt(c.y), Mathf.RoundToInt(c.z));

            if (table.ContainsKey(key))
                Debug.LogWarning($"VOX: у блоков {table[key]} и {t} одинаковый цвет, будет использован {table[key]}");
            else
                table.Add(key, t);
        }
        return table;
    }

    // -----------------------------------------------------------------
    //  МЕТОД 1: байты .vox -> массив блоков
    //  Размер массива = sizeX * sizeY * sizeZ, где Y = высота.
    //  Индекс блока: x + y * sizeX + z * sizeX * sizeY
    //  Если цвет вокселя не найден среди блоков, ставится BlockType.Error.
    // -----------------------------------------------------------------
    public static BlockType[] ConvertToBlocks(byte[] voxBytes, out int sizeX, out int sizeY, out int sizeZ)
    {
        VoxFile file = VoxReader.Read(voxBytes);
        if (file.Models.Count == 0)
            throw new Exception("В файле нет моделей");
        if (!file.HasPalette)
            Debug.LogWarning("VOX: в файле нет палитры, все цвета будут прочитаны как чёрные и станут Error");

        VoxModel m = file.Models[0];                     // берём первую модель

        // В MagicaVoxel вверх идёт Z, у нас Y, поэтому Y и Z меняем местами
        sizeX = m.SizeX;
        sizeY = m.SizeZ;
        sizeZ = m.SizeY;

        var blocks = new BlockType[sizeX * sizeY * sizeZ];
        Array.Fill(blocks, BlockType.Air);

        var table = BuildColorTable();
        int errors = 0;

        for (int vz = 0; vz < m.SizeZ; vz++)
            for (int vy = 0; vy < m.SizeY; vy++)
                for (int vx = 0; vx < m.SizeX; vx++)
                {
                    byte c = m.Indices[vx + vy * m.SizeX + vz * m.SizeX * m.SizeY];
                    if (c == 0) continue;                        // пусто

                    Color32 col = file.Palette[c - 1];

                    BlockType type;
                    if (!table.TryGetValue(Pack(col.r, col.g, col.b), out type))
                    {
                        type = BlockType.Error;
                        errors++;
                    }

                    int x = vx;
                    int y = vz;
                    int z = vy;
                    blocks[x + y * sizeX + z * sizeX * sizeY] = type;
                }

        if (errors > 0)
            Debug.LogWarning($"VOX: {errors} вокселей с неизвестным цветом стали блоком Error (фиолетовые)");

        return blocks;
    }

    // -----------------------------------------------------------------
    //  МЕТОД 2: массив блоков -> ассет ChunkDataObject
    //  assetPath, например: "Assets/Structures/Castle.asset"
    //  Если ассет уже есть, он обновляется, а не дублируется.
    // -----------------------------------------------------------------
    public static ChunkDataObject SaveToAsset(BlockType[] blocks, int sizeX, int sizeY, int sizeZ, string assetPath)
    {
        string dir = Path.GetDirectoryName(assetPath);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

        var obj = AssetDatabase.LoadAssetAtPath<ChunkDataObject>(assetPath);
        bool isNew = obj == null;
        if (isNew) obj = ScriptableObject.CreateInstance<ChunkDataObject>();

        obj.Blocks = blocks;
        obj.Size_X = sizeX;
        obj.Size_Y = sizeY;
        obj.Size_Z = sizeZ;

        if (isNew) AssetDatabase.CreateAsset(obj, assetPath);
        else EditorUtility.SetDirty(obj);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log($"VOX сохранён: {assetPath} ({sizeX}x{sizeY}x{sizeZ})");
        return obj;
    }

    // -----------------------------------------------------------------
    //  Удобная обёртка: путь к .vox -> готовый ассет за один вызов
    // -----------------------------------------------------------------
    public static ChunkDataObject Import(string voxFilePath, string assetPath)
    {
        BlockType[] blocks = ConvertToBlocks(File.ReadAllBytes(voxFilePath), out int sx, out int sy, out int sz);
        return SaveToAsset(blocks, sx, sy, sz, assetPath);
    }

    // -----------------------------------------------------------------
    //  Пункты меню Unity
    // -----------------------------------------------------------------
    [MenuItem("Tools/Import VOX")]
    static void ImportFromMenu()
    {
        string voxPath = EditorUtility.OpenFilePanel("Выбери .vox файл", "", "vox");
        if (string.IsNullOrEmpty(voxPath)) return;

        string name = Path.GetFileNameWithoutExtension(voxPath);
        string assetPath = EditorUtility.SaveFilePanelInProject(
            "Куда сохранить", name, "asset", "Выбери папку внутри Assets");
        if (string.IsNullOrEmpty(assetPath)) return;

        try
        {
            Import(voxPath, assetPath);
        }
        catch (Exception e)
        {
            Debug.LogError("VOX: не удалось импортировать: " + e.Message);
        }
    }

    // Подсказка: какими цветами рисовать в MagicaVoxel
    [MenuItem("Tools/Print Block Colors")]
    static void PrintBlockColors()
    {
        foreach (BlockType t in Enum.GetValues(typeof(BlockType)))
        {
            Vector4 c = t.GetColor();
            int r = Mathf.RoundToInt(c.x), g = Mathf.RoundToInt(c.y), b = Mathf.RoundToInt(c.z);
            Debug.Log($"{t}: RGB({r}, {g}, {b})   HEX #{r:X2}{g:X2}{b:X2}");
        }
    }
}
#endif