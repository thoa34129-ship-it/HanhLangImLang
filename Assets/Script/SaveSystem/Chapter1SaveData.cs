using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class Chapter1SaveData
{
    
    public int version = 1;
    public Chapter2SaveData chapter2;

    // JsonUtility can allocate an empty nested object for legacy saves.
    public bool IsChapter2 => version == 2 && chapter2 != null;

    public string checkpointId;
    public string savedUtc;
    public bool manualSave;
    public string saveName;
    public float viewPitch;
    public string scenePath;

    public Vector3 playerPosition;
    public Vector3 playerEuler;

    public bool hasRoomKey;
    public bool driverConversationFinished;
    public float hour;

    public Chapter1ProgressData progress;

    public Vector3 suitcasePosition;
    public Vector3 suitcaseEuler;
    public Vector3 suitcaseScale;

    public List<Chapter1DoorData> doors =
        new List<Chapter1DoorData>();
}

[Serializable]
public class Chapter1ProgressData
{
    public int currentStep;
    public int firstNightStage;
    public bool hasUnlockedRoom403;

    public bool hasPlacedSuitcase;
    public bool hasRested;
    public bool hasEnteredBedroom;

    public bool apartmentLightHintShown;
    public bool apartmentSettlingHintShown;
    public bool apartmentBedroomHintShown;
    public bool bedroomSettlingHintShown;

    public bool hasApartmentLightState;
    public bool apartmentLightsOn;
    public bool hasTurnedOnApartmentLights;

    public List<Chapter1LightData> roomLights =
        new List<Chapter1LightData>();

    public List<string> roomsEverLit =
        new List<string>();
}

[Serializable]
public class Chapter1LightData
{
    public string id;
    public bool on;
}

[Serializable]
public class Chapter1DoorData
{
    public string id;
    public bool open;
}