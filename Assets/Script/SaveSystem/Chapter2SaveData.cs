using System;
using System.Collections.Generic;

[Serializable]
public class Chapter2SaveData
{
    public string step;
    public bool hasFlashlight;
    public bool flashlightOffered;
    public bool hasOpenedSuitcase;
    public bool hasRestoredFloorPower;
    public bool hasHeardBasementNoise;
    public bool roomReflectionStarted;
    public bool roomReflectionFinished;
    public bool galinaBoxPulledOut;
    public bool galinaBoxOpened;
    public bool hasReadGalinaLedger;
    public bool hasReadResidentRecord406;
    public bool hasMaintenanceKeys;
    public bool apartment405Unlocked;
    public bool apartment408Unlocked;
    public int archiveEvidence;
    public bool opened403Archive;
    public bool locConfessed;
    public bool copiedArchive;
    public int ending;
    public Chapter2ItemDrop flashlightDrop;
    public Chapter2ItemDrop maintenanceKeysDrop;
    public List<string> roomItems = new List<string>();
    public List<Chapter1LightData> lightsBeforeBlackout = new List<Chapter1LightData>();
    public List<Chapter1LightData> switches = new List<Chapter1LightData>();
}

[Serializable]
public class Chapter2ItemDrop
{
    public string scenePath;
    public UnityEngine.Vector3 position;
    public float yaw;
}
