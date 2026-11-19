using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;

public class Part
{
    public string PartName { get; set; }
    public int Height { get; set; }
    public int Width { get; set; }
    public int Depth { get; set; }
    public double PartWeight { get; set; }
    public int Qty { get; set; }

    public Part(string partName, int width, int height, int depth, double partWeight, int qty)
    {
        Debug.WriteLine($"Creating Part: Name={partName}, Width={width}, Height={height}, Depth={depth}, Weight={partWeight}, Qty={qty}");
        
        PartName = partName;
        Height = height;
        Width = width;
        Depth = depth;
        PartWeight = partWeight;
        Qty = qty;
    }

    // Method to provide all possible orientations of parts
    public HashSet<(int, int, int)> Orientations()
    {
        var dims = new List<int> { Width, Height, Depth };
        var result = new HashSet<(int, int, int)>();

        void Permute(List<int> arr, int k)
        {
            if (k == arr.Count)
            {
                result.Add((arr[0], arr[1], arr[2]));
                return;
            }
            for (int i = k; i < arr.Count; i++)
            {
                (arr[k], arr[i]) = (arr[i], arr[k]);
                Permute(arr, k + 1);
                (arr[k], arr[i]) = (arr[i], arr[k]);
            }
        }

        Permute(dims, 0);
        return result;
    }

    // Method to provide fixedOrientation
    public List<int> FixedOrientations()
    {
        return new List<int> { Width, Height, Depth };
    }
}

public class Bin
{
    public int BinNo { get; set; }
    public int BinWidth { get; set; }
    public int BinHeight { get; set; }
    public int BinDepth { get; set; }

    public Bin(int binNo, int binWidth, int binHeight, int binDepth)
    {
        BinNo = binNo;
        BinWidth = binWidth;
        BinHeight = binHeight;
        BinDepth = binDepth;
    }

    // Checks if a part fits inside the bin at a given position
    public bool Fit(List<int> partDim, int x, int y, int z, double weight)
    {
        // Dimensions of the part
        int w = (int)partDim[0];
        int h = (int)partDim[1];
        int d = (int)partDim[2];

        // Checking if part goes beyond bin dimensions
        if ((x + w > BinWidth) || (y + h > BinHeight) || (z + d > BinDepth))
        {
            return false;
        }

        // Current bin contents from application
        var currentBinParts = GlobalData.BinPartData
            .Where(part => Convert.ToInt32(part["binNo"]) == BinNo)
            .ToList();

        double allocatedWeight = currentBinParts.Sum(part => Convert.ToDouble(part["partTotalweight"]));
        double totalWeightWithNew = allocatedWeight + weight;

        // Checking all parts in bin going beyond max capacity
        // if (totalWeightWithNew + this.binMaxCapacity > ...) return false;

        var partOccupiedParticularBin = GlobalData.OccupiedBinPos
            .Where(part => Convert.ToInt32(part["BinNo"]) == BinNo)
            .ToList();

        // Checking if the new part can fit inside the bin or not
        foreach (var binData in partOccupiedParticularBin)
        {
            int ox = Convert.ToInt32(binData["XPosition"]);
            int oy = Convert.ToInt32(binData["YPosition"]);
            int oz = Convert.ToInt32(binData["ZPosition"]);
            int oh = Convert.ToInt32(binData["partHeight"]);
            int ow = Convert.ToInt32(binData["partWidth"]);
            int od = Convert.ToInt32(binData["partDepth"]);

            bool noOverlap = (x + w <= ox || x >= ox + ow ||
                               y + h <= oy || y >= oy + oh ||
                               z + d <= oz || z >= oz + od);

            if (!noOverlap)
            {
                return false;
            }
        }

        return true;
    }

    // Method to place part inside a bin
    public bool PlacePart(Part part, int binNo)
    {
        var orientation = part.FixedOrientations();
        int step = 1;

        // Checking if part fits in the bin or not
        for (int x = 0; x < (int)BinWidth; x += step) // through each width of the bin
        {
            for (int y = 0; y < (int)BinHeight; y += step) // through each height of the bin
            {
                for (int z = 0; z < (int)BinDepth; z += step) // through each depth of the bin
                {
                    if (Fit(orientation, x, y, z, part.PartWeight)) // returns true when part fits the bin
                    {
                        Dictionary<string, object>? existing = null;

                        // Check if binNo already exists
                        foreach (var b in GlobalData.BinPartData)
                        {
                            if (Convert.ToInt32(b["binNo"]) == BinNo)
                            {
                                existing = b;
                                break;
                            }
                        }

                        if (existing != null)
                        {
                            // Update existing entry
                            existing["partTotalqty"] = Convert.ToInt32(existing["partTotalqty"]) + part.Qty;
                            existing["partTotalweight"] = Convert.ToDouble(existing["partTotalweight"]) + part.PartWeight;
                        }
                        else
                        {
                            // Inserting new entry
                            var data = new Dictionary<string, object>
                            {
                                ["part"] = part.PartName,
                                ["partHeight"] = part.Height * 10,
                                ["partWidth"] = part.Width * 10,
                                ["partDepth"] = part.Depth * 10,
                                ["partTotalweight"] = part.PartWeight,
                                ["partTotalqty"] = part.Qty,
                                ["binNo"] = binNo,
                                ["ProcessId"] = ProcessIdSetter.GetProcessId()
                            };
                            GlobalData.BinPartData.Add(data);
                        }

                        // Appending position data
                        var occupiedBinData = new Dictionary<string, object>
                        {
                            ["BinNo"] = BinNo,
                            ["XPosition"] = x,
                            ["YPosition"] = y,
                            ["ZPosition"] = z,
                            ["partHeight"] = part.Height,
                            ["partWidth"] = part.Width,
                            ["partDepth"] = part.Depth,
                            ["ProcessId"] = ProcessIdSetter.GetProcessId()
                        };

                        GlobalData.OccupiedBinPos.Add(occupiedBinData);

                        return true;
                    }
                }
            }
        }

        return false;
    }
}