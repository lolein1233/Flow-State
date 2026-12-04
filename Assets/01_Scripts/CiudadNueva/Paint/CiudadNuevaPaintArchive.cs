using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// Each marked wall has an independent bounded file. Repainting one wall never
// rewrites the other pieces, and the stable ID is independent of scene instance IDs.
internal static class CiudadNuevaPaintArchive
{
    const int Format = 0x434E5001;
    const int StampBytes = 4 * 12 + 4 + 2 * 16;
    const int CellBytes = 12;
    const int MaxStamps = 4096 * GraffitiSurfaceCanvas.MaxCanvasesPerSurface;

    internal static string FileFor(string folder, string id)
    {
        string encoded = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(id))
            .TrimEnd('=').Replace('/', '_').Replace('+', '-');
        return Path.Combine(folder, encoded + ".bin");
    }

    internal static void Write(string file, CiudadNuevaPaintSurface surface)
    {
        var chunks = surface.GetComponentsInChildren<GraffitiSurfaceCanvas>(true);
        int count = 0;
        foreach (var chunk in chunks)
            if (chunk.transform.parent == surface.transform) count += chunk.GetStampCount();

        Directory.CreateDirectory(Path.GetDirectoryName(file));
        string temp = file + ".tmp";
        using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(Format);
            writer.Write(surface.lastExpansion);
            writer.Write(surface.CoveredCells);
            writer.Write(count);
            foreach (var cell in surface.cells)
            {
                writer.Write(cell.x);
                writer.Write(cell.y);
                writer.Write(cell.z);
            }
            foreach (var chunk in chunks)
            {
                if (chunk.transform.parent != surface.transform) continue;
                for (int i = 0; i < chunk.GetStampCount(); i++)
                {
                    var stamp = chunk.GetLocalStamp(i);
                    Write(writer, stamp.bottomLeft);
                    Write(writer, stamp.bottomRight);
                    Write(writer, stamp.topRight);
                    Write(writer, stamp.topLeft);
                    writer.Write(stamp.color.r);
                    writer.Write(stamp.color.g);
                    writer.Write(stamp.color.b);
                    writer.Write(stamp.color.a);
                    Write(writer, stamp.profile);
                    Write(writer, stamp.spray);
                }
            }
            writer.Flush();
            stream.Flush(true);
        }
        if (File.Exists(file)) File.Replace(temp, file, null);
        else File.Move(temp, file);
    }

    internal static void Restore(string file, CiudadNuevaPaintSurface surface, Material material)
    {
        if (!File.Exists(file)) return;
        using (var stream = File.OpenRead(file))
        using (var reader = new BinaryReader(stream))
        {
            if (reader.ReadInt32() != Format) throw new InvalidDataException("Formato de graffiti desconocido.");
            long lastExpansion = reader.ReadInt64();
            int cells = reader.ReadInt32();
            int count = reader.ReadInt32();
            if (lastExpansion < 0 || count < 0 || count > MaxStamps || cells < 0 || cells > count ||
                stream.Length - stream.Position != (long)cells * CellBytes + (long)count * StampBytes)
                throw new InvalidDataException("Datos de graffiti incompletos.");

            var restoredCells = new List<Vector3Int>(cells);
            for (int i = 0; i < cells; i++)
                restoredCells.Add(new Vector3Int(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32()));

            GraffitiSurfaceCanvas chunk = null;
            for (int i = 0; i < count; i++)
            {
                if (chunk == null || chunk.IsFull)
                    chunk = GraffitiSurfaceCanvas.GetOrCreate(surface.transform, material);
                if (chunk == null) throw new InvalidDataException("La superficie está llena.");
                chunk.AppendLocalStamp(new GraffitiSurfaceCanvas.Stamp {
                    bottomLeft = Read3(reader), bottomRight = Read3(reader),
                    topRight = Read3(reader), topLeft = Read3(reader),
                    color = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte()),
                    profile = Read4(reader), spray = Read4(reader)
                });
            }
            surface.cells.UnionWith(restoredCells);
            surface.lastExpansion = lastExpansion;
        }
    }

    static void Write(BinaryWriter writer, Vector3 value)
    {
        writer.Write(value.x);
        writer.Write(value.y);
        writer.Write(value.z);
    }

    static void Write(BinaryWriter writer, Vector4 value)
    {
        writer.Write(value.x);
        writer.Write(value.y);
        writer.Write(value.z);
        writer.Write(value.w);
    }

    static Vector3 Read3(BinaryReader reader) =>
        new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

    static Vector4 Read4(BinaryReader reader) =>
        new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
}
