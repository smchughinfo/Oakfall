static class WyldLocData
{
    // Only the 12 NEW cards (WYL13-24). WYL01-12's loc entries already exist
    // in the live resources.assets from the v1 build and are unchanged in v4.
    public static readonly Dictionary<string, string> NewEntries = new()
    {
        ["CARD_WYL13_NAME"] = "Bramble Mail",
        ["CARD_WYL13_DESCRIPTION"] = "+1 Fight for next 2 turns.",
        ["CARD_WYL13_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL13_FLAVORTEXT"] = "It bites the wearer once, so it remembers whom to guard.",
        ["CARD_WYL13_FLAVORTEXTAUTHOR"] = "~ Smith-song of the Thornworks",

        ["CARD_WYL14_NAME"] = "Wayfinder's Bark-Map",
        ["CARD_WYL14_DESCRIPTION"] = "+1 Wits for next 2 turns.",
        ["CARD_WYL14_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL14_FLAVORTEXT"] = "The roads move now. Buy the map that moves with them.",
        ["CARD_WYL14_FLAVORTEXTAUTHOR"] = "~ Deepwood charm-seller",

        ["CARD_WYL15_NAME"] = "Wyldstone Cache",
        ["CARD_WYL15_DESCRIPTION"] = "+1 Spirit Stone.",
        ["CARD_WYL15_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL15_FLAVORTEXT"] = "The stones sing loudest where the Oak fell.",
        ["CARD_WYL15_FLAVORTEXTAUTHOR"] = "~ Pilgrim's field-notes",

        ["CARD_WYL16_NAME"] = "Offering Bowl",
        ["CARD_WYL16_DESCRIPTION"] = "+2 Prestige.",
        ["CARD_WYL16_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL16_FLAVORTEXT"] = "Every coin she owned went into the bowl. The village ate that winter, and the songs still name her.",
        ["CARD_WYL16_FLAVORTEXTAUTHOR"] = "~ Songs of the First Forest",

        ["CARD_WYL17_NAME"] = "Mirefall",
        ["CARD_WYL17_DESCRIPTION"] = "Teleport target Creature to the nearest Swamp tile.",
        ["CARD_WYL17_TARGETTEXT"] = "Play to Creature",
        ["CARD_WYL17_FLAVORTEXT"] = "The mire is patient. The mire is closer than you think.",
        ["CARD_WYL17_FLAVORTEXTAUTHOR"] = "~ Creed of the Blighted",

        ["CARD_WYL18_NAME"] = "Withering Whisper",
        ["CARD_WYL18_DESCRIPTION"] = "-1 Fight for next 2 turns.",
        ["CARD_WYL18_TARGETTEXT"] = "Play to Creature",
        ["CARD_WYL18_FLAVORTEXT"] = "One word in the right ear, and the sword grows heavy.",
        ["CARD_WYL18_FLAVORTEXTAUTHOR"] = "~ Whisper recorded at the Hollow",

        ["CARD_WYL19_NAME"] = "Deepwood Reverie",
        ["CARD_WYL19_DESCRIPTION"] = "Gain 1 temporary Spell.",
        ["CARD_WYL19_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL19_FLAVORTEXT"] = "She slept beneath the new canopy, and woke knowing things.",
        ["CARD_WYL19_FLAVORTEXTAUTHOR"] = "~ Dreambook of the Deep Court",

        ["CARD_WYL20_NAME"] = "Roots Remember",
        ["CARD_WYL20_DESCRIPTION"] = "Teleport to the nearest Stone Circle.",
        ["CARD_WYL20_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL20_FLAVORTEXT"] = "Every circle of stones was a seed, once. The roots still know the way home.",
        ["CARD_WYL20_FLAVORTEXTAUTHOR"] = "~ Stonesinger's teaching",

        ["CARD_WYL21_NAME"] = "Secrets of the Hollow",
        ["CARD_WYL21_DESCRIPTION"] = "Steal 1 Wits from target player.",
        ["CARD_WYL21_TARGETTEXT"] = "Play to Creature",
        ["CARD_WYL21_FLAVORTEXT"] = "What the Worm hears, its agents sell.",
        ["CARD_WYL21_FLAVORTEXTAUTHOR"] = "~ Ledger of the Hollow Market",

        ["CARD_WYL22_NAME"] = "Whispered Blame",
        ["CARD_WYL22_DESCRIPTION"] = "Steal 1 Prestige from target player.",
        ["CARD_WYL22_TARGETTEXT"] = "Play to Creature",
        ["CARD_WYL22_FLAVORTEXT"] = "When the Banes came, someone left the gate open. Names were named.",
        ["CARD_WYL22_FLAVORTEXTAUTHOR"] = "~ Night-watch saying",

        ["CARD_WYL23_NAME"] = "Terror of the Treeline",
        ["CARD_WYL23_DESCRIPTION"] = "Teleport target Creature to the nearest Plains tile.",
        ["CARD_WYL23_TARGETTEXT"] = "Play to Creature",
        ["CARD_WYL23_FLAVORTEXT"] = "No shame in running from the Wyldwood. The shame is thinking you chose to.",
        ["CARD_WYL23_FLAVORTEXTAUTHOR"] = "~ Traveller's warning",

        ["CARD_WYL24_NAME"] = "Fingers of the Mire",
        ["CARD_WYL24_DESCRIPTION"] = "Steal 2 Gold from every other player.",
        ["CARD_WYL24_TARGETTEXT"] = "Play to Hero",
        ["CARD_WYL24_FLAVORTEXT"] = "The bog returns nothing. Polly, however, offers a finder's fee.",
        ["CARD_WYL24_FLAVORTEXTAUTHOR"] = "~ Polly the Trickster",
    };
}
