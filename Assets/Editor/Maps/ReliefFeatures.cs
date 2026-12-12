// The terrain heightmap has no roofs, boardwalks or interior passages. These surveyed
// decorations are in scene X/Z coordinates. Quest targets and travel points are never baked.
internal sealed partial class ReliefPlate
{
    partial void DrawFeatures()
    {
        switch (level)
        {
            case 1: HomeIsland(); break;
            case 2: Strait(); break;
            case 3: Ruins(); break;
        }
    }

    private void SurveyRoads()
    {
        if (trails == null) return;
        foreach (var trail in trails)
            if (trail != null && trail.paintRoad && trail.OutboundCount >= 2 && trail.OutboundCount <= trail.points.Length)
                Road(SurveyXZ(trail.points, 0, trail.OutboundCount));
    }

    private static float[] SurveyXZ(UnityEngine.Vector3[] points, int start, int end)
    {
        var result = new float[(end - start) * 2];
        for (int i = start; i < end; ++i)
        {
            result[2 * (i - start)] = points[i].x;
            result[2 * (i - start) + 1] = points[i].z;
        }
        return result;
    }

    // Start the cutaway at the eastern cave mouth. Sharing the survey with
    // navigation prevents a collider change from leaving a second, stale route.
    private float[] CavernPassage()
    {
        if (trails != null)
            foreach (var trail in trails)
            {
                if (trail == null || trail.goal != "Yellow Gem" || trail.points == null) continue;
                for (int i = 0; i < trail.points.Length - 1; ++i)
                {
                    var p = trail.points[i];
                    if ((p.x - 103) * (p.x - 103) + (p.z - 33) * (p.z - 33) <= 16)
                        return SurveyXZ(trail.points, i, trail.OutboundCount);
                }
            }
        throw new System.InvalidOperationException("Level3 needs a Yellow Gem trail passing the cave mouth (103, 33).");
    }

    private void HomeIsland()
    {
        Grove(6, 162, 127, 18, 26);
        Grove(13, 92, 131, 23, 38);
        Grove(22, 49, 63, 28, 42);
        Grove(9, 151, 245, 43, 86);
        Grove(48, 210, 224, 30, 56);
        Grove(24, 246, 199, 28, 50);
        Grove(45, 110, 205, 15, 24);
        Grove(93, 170, 199, 19, 26);
        Grove(53, 74, 202, 11, 14);
        Grove(31, 198, 140, 21, 21);
        Grove(65, 126, 127, 12, 18);
        SurveyRoads();
        // The village road, pass, eastern lakeside path and coastal trail.
        Road(33,125, 35,132);
        Road(38,113, 37,92, 37.7f,82, 34,75, 37,66, 44,61, 62,57, 73,47);
        Road(74,103, 59,90, 51,82, 46,85, 42,85, 38,82);
        Dot(0x394739, 5.5f, .85f, 43.5f,80);
        Dot(0x888777, 4.8f, 1, 43,81);
        Dot(0xc4b381, 2.8f, .8f, 42.5f,81.5f);
        Road(35,132, 49,132, 62,130, 81,133, 101,136, 116,145, 130,165, 136,182, 151,199, 170,214);
        Road(74,103, 89,114, 94,121, 99,136);
        Road(86,97, 94,103, 132,115, 157,117, 179,130, 189,143, 193,158, 191,181, 185,200, 177,214, 170,214);
        Houses(168,97, 42,123, 29,112, 28,131, 34,55, 42,44, 64,43, 75,48, 69,65,
               63,76, 110,136, 116,109, 125,131, 164,147, 158,133, 195,140, 201,146, 204,158);
        Bridge(26,274, 28,290, 4);
        Bridge(24,289, 31,289, 3);
    }

    private void Strait()
    {
        Road(102,183, 106,190);
        Road(166,232, 154,247, 124,254, 90,252, 78,240, 54,228, 28,205, 23,194, 26,188, 23,180, 16,185);
        Road(91,60, 92,55, 100,46, 76,56, 59,62, 37,63);
        Road(234,23, 246,24, 266,18);
        Grove(12, 87, 186, 12, 11);
        Grove(7, 129, 186, 15, 17);
        Grove(9, 132, 205, 8, 9);
        Grove(21, 100, 39, 10, 9);
        SurveyRoads();
        Houses(84,175, 109,181, 117,178, 93,44, 26,282);
        Bridge(102,153, 102,184, 4);
        Bridge(92,154, 106,154, 3.5f);
        Bridge(96,166, 111,166, 3);
        Bridge(91,57, 91,63, 3);
        Bridge(234,21, 234,26, 3);
        Wreck(245,81, 25, 1.25f);
        Platform(48,57, 14);
        Platform(266,18, 15);
        Platform(18,186, 12);
        if (upper)
        {
            Stroke(0x4c3727, 2, 1, 236,236, 227,236, 226,226, 226,219, 229,188, 244,180, 259,188, 259,224, 249,238, 243,238);
            Road(240,238, 245,231, 244,224, 245,219, 235,217);
            Houses(226,226, 245,212, 250,198, 239,197, 244,232);
        }
        else
        {
            // The sea passage is directly below the camp.
            Cutaway(true, 236,119, 236,144, 235,160, 237,178, 236,192, 237,211);
            Road(237,212, 237,221, 241,225);
            Bridge(237,212, 237,221, 5);
            Platform(241,225, 11);
        }
    }

    private void Ruins()
    {
        SurveyRoads();
        Wreck(-98,91, 45, -.55f);
        // The route over the ridge connects the two levels.
        Road(-45,51, -73,28, -82,27, -91,16, -93,3, -108,-22, -107,-62, -99,-74, -79,-60);
        if (!upper)
        {
            // Underground cutaway from the eastern entrance to the low rock at the south exit.
            var cave = RoundCorners(RoundCorners(CavernPassage()));
            Cutaway(false, cave);
            Stroke(0xc2efce, 1.3f, .74f, cave);
            Stroke(0x243e48, 2, .96f, 33,94, 34,99);
            Stroke(0x243e48, 2, .96f, -27,61, -20,61);
            Road(119,-103, 118,-51, 118,-15, 109,-2, 84,-2, 66,-9, 65,-62, 70,-81);
            Road(66,-9, 81,33, 101,33, 102,36);
            Road(-23,35, -39,41, -46,59, -70,80, -92,83, -101,92);
            Bridge(2,17, 2,49, 8, true);
            Platform(3,-16, 59);
            Pillar(-44,-36);
            Pillar(-31,14);
            Pillar(37,15);
            Pillar(51,-37);
            Bridge(-12,-60, 15,-60, 13, true);
            return;
        }
        else
        {
            Bridge(-80,-61, -44,-36, 6, true);
            Platform(3,-16, 58);
            Bridge(-44,-36, -21,-25, 7, true);
            Bridge(-31,14, -15,4, 7, true);
            Bridge(37,15, 20,5, 7, true);
            Bridge(51,-37, 26,-25, 7, true);
        }
        Platform(-44,-36, 25);
        Platform(-31,14, 23);
        Platform(37,15, 23);
        Platform(51,-37, 26);
    }
}
