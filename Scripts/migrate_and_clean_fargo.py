import os
import shutil
import re

from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parent.parent
SOURCE_DIR = str(REPO_ROOT / "TModSource" / "Fargowiltas" / "v3.3.6.7" / "Source")
TARGET_DIR = str(REPO_ROOT / "Mods" / "Fargowiltas" / "Fargowiltas")

def step1_copy_sources():
    print("=== Step 1: Copying .cs source files ===")
    copied_count = 0
    for root, dirs, files in os.walk(SOURCE_DIR):
        for f in files:
            if f.endswith(".cs"):
                src_path = os.path.join(root, f)
                rel_path = os.path.relpath(src_path, SOURCE_DIR)
                dest_path = os.path.join(TARGET_DIR, rel_path)
                dest_dir = os.path.dirname(dest_path)
                os.makedirs(dest_dir, exist_ok=True)
                shutil.copy2(src_path, dest_path)
                copied_count += 1

    print(f"Total .cs files copied: {copied_count}")

    # Remove temporary skeleton class if present
    skeleton_file = os.path.join(TARGET_DIR, "FargowiltasMod.cs")
    if os.path.exists(skeleton_file):
        os.remove(skeleton_file)
        print(f"Removed skeleton class: {skeleton_file}")
    
    return copied_count

def clean_file_content(rel_path, content):
    modified = False
    
    # Handle UTF-8 BOM
    if content.startswith('\ufeff'):
        content = content[1:]
        modified = True
    
    # 1. Namespace redirections & invalid usings
    lines = content.splitlines()
    new_lines = []
    
    for line in lines:
        stripped = line.strip()
        
        # Remove invalid / external usings
        if re.match(r'^using\s+Terraria\.ModLoader\.Config\s*;', stripped):
            modified = True
            continue
        if re.match(r'^using\s+Terraria\.ModLoader\.Default\s*;', stripped):
            modified = True
            continue
        if re.match(r'^using\s+static\s+Terraria\.ModLoader\.PlayerDrawLayer\s*;', stripped):
            modified = True
            continue
            
        # Replace namespace imports
        if re.match(r'^using\s+Terraria\.ModLoader\s*;', stripped):
            indent = line[:len(line) - len(line.lstrip())]
            new_lines.append(f"{indent}using TPML.Content;")
            modified = True
            continue
        if re.match(r'^using\s+Terraria\.ModLoader\.IO\s*;', stripped):
            indent = line[:len(line) - len(line.lstrip())]
            new_lines.append(f"{indent}using TPML.Content.IO;")
            modified = True
            continue
        if re.match(r'^using\s+static\s+Terraria\.ModLoader\.ModContent\s*;', stripped):
            indent = line[:len(line) - len(line.lstrip())]
            new_lines.append(f"{indent}using static TPML.Content.ModContent;")
            modified = True
            continue
            
        new_lines.append(line)
        
    content = "\n".join(new_lines)
    if not content.endswith("\n"):
        content += "\n"

    # Replace inline qualified names
    if "Terraria.ModLoader.ModContent" in content:
        content = content.replace("Terraria.ModLoader.ModContent", "TPML.Content.ModContent")
        modified = True
    if "Terraria.ModLoader.IO" in content:
        content = content.replace("Terraria.ModLoader.IO", "TPML.Content.IO")
        modified = True
    if "Terraria.ModLoader.Default" in content:
        content = content.replace("Terraria.ModLoader.Default", "TPML.Content")
        modified = True
    if "Terraria.ModLoader.Config" in content:
        content = content.replace("Terraria.ModLoader.Config", "TPML.Content")
        modified = True
        
    # 2. DamageType boolean mapping
    # Item.DamageType = DamageClass.Melee; -> Item.melee = true;
    # Item.DamageType = DamageClass.Ranged; -> Item.ranged = true;
    # Item.DamageType = DamageClass.Magic; -> Item.magic = true;
    # Item.DamageType = DamageClass.Summon; -> Item.summon = true;
    # Item.DamageType = DamageClass.Default; -> // Item.DamageType = DamageClass.Default;
    # Projectile.DamageType = ...; -> // Projectile.DamageType = ...;
    if "DamageType" in content:
        content, c1 = re.subn(r'Item\.DamageType\s*=\s*DamageClass\.Melee\s*;', 'Item.melee = true;', content)
        content, c2 = re.subn(r'Item\.DamageType\s*=\s*DamageClass\.Ranged\s*;', 'Item.ranged = true;', content)
        content, c3 = re.subn(r'Item\.DamageType\s*=\s*DamageClass\.Magic\s*;', 'Item.magic = true;', content)
        content, c4 = re.subn(r'Item\.DamageType\s*=\s*DamageClass\.Summon\s*;', 'Item.summon = true;', content)
        content, c5 = re.subn(r'Item\.DamageType\s*=\s*DamageClass\.Default\s*;', '// Item.DamageType = DamageClass.Default;', content)
        content, c6 = re.subn(r'Projectile\.DamageType\s*=\s*([^;]+);', r'// Projectile.DamageType = \1;', content)
        if c1 or c2 or c3 or c4 or c5 or c6:
            modified = True

    # 3. Cross-mod dead code pruning & [ExtendsFromMod]
    if "[ExtendsFromMod" in content:
        content = re.sub(r'\[ExtendsFromMod\([^\]]+\)\]\s*', '', content)
        modified = True

    # Specific file adjustments for cross-mod calls
    if rel_path == "FargoUtils.cs":
        content = content.replace(
            'public static bool EternityMode => Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool) ModLoader.GetMod("FargowiltasSouls").Call("EternityMode");',
            'public static bool EternityMode => false; // Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool) ModLoader.GetMod("FargowiltasSouls").Call("EternityMode");'
        )
        modified = True

    if rel_path == "DevianttDialogueTracker.cs":
        content = content.replace(
            '(name) => !Main.LocalPlayer.buffImmune[BuffID.Suffocation] && !(bool)(ModLoader.GetMod("FargowiltasSouls").Call("PureHeart") ?? false)',
            '(name) => !Main.LocalPlayer.buffImmune[BuffID.Suffocation]'
        )
        content = content.replace(
            '(name) => !NPC.downedDeerclops && !(bool)(ModLoader.GetMod("FargowiltasSouls").Call("PureHeart") ?? false)',
            '(name) => !NPC.downedDeerclops'
        )
        content = content.replace(
            '(name) => Main.hardMode && !(bool)(ModLoader.GetMod("FargowiltasSouls").Call("PureHeart") ?? false)',
            '(name) => Main.hardMode'
        )
        modified = True

    if rel_path == "Fargowiltas.cs":
        # Ensure PostSetupContent doesn't query ModLoader for other mods
        old_pattern = """            try
            {
                foreach (string mod in mods)
                {
                    ModLoaded[mod] = ModLoader.TryGetMod(mod, out Mod otherMod);
                }
            }
            catch (Exception e)
            {
                Logger.Error("Fargowiltas PostSetupContent Error: " + e.StackTrace + e.Message);
            }"""
        new_pattern = """            // ModLoaded dictionary defaults to false for all unported external mods in TPML
            /*
            try
            {
                foreach (string mod in mods)
                {
                    ModLoaded[mod] = ModLoader.TryGetMod(mod, out Mod otherMod);
                }
            }
            catch (Exception e)
            {
                Logger.Error("Fargowiltas PostSetupContent Error: " + e.StackTrace + e.Message);
            }
            */"""
        if old_pattern in content:
            content = content.replace(old_pattern, new_pattern)
            modified = True
            
        old_wiki_block = """            if (ModLoader.TryGetMod("Wikithis", out Mod wikithis) && !Main.dedServ)
            {
                wikithis.Call("AddModURL", this, "https://fargosmods.wiki.gg/wiki/{}");

                // You can also use call ID for some calls!
                //wikithis.Call(0, this, "https://examplemod.wiki.gg/wiki/{}");

                // Alternatively, you can use this instead, if your wiki is on terrariamods.fandom.com
                //wikithis.Call(0, this, "https://terrariamods.fandom.com/wiki/Example_Mod/{}");
                //wikithis.Call("AddModURL", this, "https://terrariamods.fandom.com/wiki/Example_Mod/{}");

                // If there wiki on other languages (such as russian, spanish, chinese, etch), then you can also call that:
                //wikithis.Call(0, this, "https://examplemod.wiki.gg/zh/wiki/{}", GameCulture.CultureName.Chinese)

                // If you want to replace default icon for your mod, then call this. Icon should be 30x30, either way it will be cut.
                //wikithis.Call("AddWikiTexture", this, ModContent.Request<Texture2D>(pathToIcon));
                //wikithis.Call(3, this, ModContent.Request<Texture2D>(pathToIcon));
            }"""
        new_wiki_block = """            // Wikithis integration commented out for TPML
            /*
            if (ModLoader.TryGetMod("Wikithis", out Mod wikithis) && !Main.dedServ)
            {
                wikithis.Call("AddModURL", this, "https://fargosmods.wiki.gg/wiki/{}");
            }
            */"""
        if old_wiki_block in content:
            content = content.replace(old_wiki_block, new_wiki_block)
            modified = True

        old_add_caught = 'ModLoader.GetMod(modName).AddContent(item);'
        new_add_caught = '// ModLoader.GetMod(modName).AddContent(item);'
        if old_add_caught in content:
            content = content.replace(old_add_caught, new_add_caught)
            modified = True

    if rel_path == os.path.join("NPCs", "Squirrel.cs"):
        if 'bool soulsEnabled = ModLoader.TryGetMod("FargowiltasSouls", out Mod soulsMod);' in content:
            content = content.replace('bool soulsEnabled = ModLoader.TryGetMod("FargowiltasSouls", out Mod soulsMod);', 'bool soulsEnabled = false; // ModLoader.TryGetMod("FargowiltasSouls", out Mod soulsMod);')
            modified = True
        if 'public static int MaxItems => ModLoader.HasMod("ShopExpander") ? Chest.maxItems - 2 : Chest.maxItems;' in content:
            content = content.replace('public static int MaxItems => ModLoader.HasMod("ShopExpander") ? Chest.maxItems - 2 : Chest.maxItems;', 'public static int MaxItems => Chest.maxItems;')
            modified = True

    if rel_path == os.path.join("NPCs", "Abominationn.cs"):
        old_spawn = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && ((bool)ModLoader.GetMod("FargowiltasSouls").Call("MutantAlive") || (bool)ModLoader.GetMod("FargowiltasSouls").Call("AbomAlive")))
            {
                return false;
            }"""
        new_spawn = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && ((bool)ModLoader.GetMod("FargowiltasSouls").Call("MutantAlive") || (bool)ModLoader.GetMod("FargowiltasSouls").Call("AbomAlive")))
            {
                return false;
            }
            */"""
        if old_spawn in content:
            content = content.replace(old_spawn, new_spawn)
            modified = True

        old_defeat = """            if (NPC.homeless && canSayDefeatQuote && Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedAbom"))
            {
                canSayDefeatQuote = false;
                return AbomChat("Defeat");
            }"""
        new_defeat = """            /*
            if (NPC.homeless && canSayDefeatQuote && Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedAbom"))
            {
                canSayDefeatQuote = false;
                return AbomChat("Defeat");
            }
            */"""
        if old_defeat in content:
            content = content.replace(old_defeat, new_defeat)
            modified = True

        old_styx = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && Main.rand.NextBool(3))
            {
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("StyxArmor"))
                    return AbomChat("StyxArmor");
            }"""
        new_styx = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && Main.rand.NextBool(3))
            {
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("StyxArmor"))
                    return AbomChat("StyxArmor");
            }
            */"""
        if old_styx in content:
            content = content.replace(old_styx, new_styx)
            modified = True

    if rel_path == os.path.join("NPCs", "Deviantt.cs"):
        old_spawn = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DevianttAlive"))
                return false;

            return FargoServerConfig.Instance.Devi && !FargoGlobalNPC.AnyBossAlive() 
                && ((FargoWorld.DownedBools.TryGetValue("rareEnemy", out bool value) && value)
                || (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("EternityMode")));"""
        new_spawn = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DevianttAlive"))
                return false;
            */

            return FargoServerConfig.Instance.Devi && !FargoGlobalNPC.AnyBossAlive() 
                && (FargoWorld.DownedBools.TryGetValue("rareEnemy", out bool value) && value);"""
        if old_spawn in content:
            content = content.replace(old_spawn, new_spawn)
            modified = True

        old_gifts = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("EternityMode")
                && !(bool)ModLoader.GetMod("FargowiltasSouls").Call("GiftsReceived"))
            {
                ModLoader.GetMod("FargowiltasSouls").Call("GiveDevianttGifts");
                string text = Language.GetTextValue("Mods.Fargowiltas.NPCs.Deviantt.Chat.GiveGifts");
                if (Main.netMode == NetmodeID.Server)
                    ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), new Color(175, 75, 255));
                else
                    Main.NewText(text, 175, 75, 255);
                return "";
            }"""
        new_gifts = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("EternityMode")
                && !(bool)ModLoader.GetMod("FargowiltasSouls").Call("GiftsReceived"))
            {
                ModLoader.GetMod("FargowiltasSouls").Call("GiveDevianttGifts");
                string text = Language.GetTextValue("Mods.Fargowiltas.NPCs.Deviantt.Chat.GiveGifts");
                if (Main.netMode == NetmodeID.Server)
                    ChatHelper.BroadcastChatMessage(NetworkText.FromLiteral(text), new Color(175, 75, 255));
                else
                    Main.NewText(text, 175, 75, 255);
                return "";
            }
            */"""
        if old_gifts in content:
            content = content.replace(old_gifts, new_gifts)
            modified = True

        old_armor = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && Main.rand.NextBool())
            {
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("EridanusArmor"))
                    return DeviChat("EridanusArmor");

                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("NekomiArmor"))
                    return DeviChat("NekomiArmor");
            }"""
        new_armor = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && Main.rand.NextBool())
            {
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("EridanusArmor"))
                    return DeviChat("EridanusArmor");

                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("NekomiArmor"))
                    return DeviChat("NekomiArmor");
            }
            */"""
        if old_armor in content:
            content = content.replace(old_armor, new_armor)
            modified = True

        old_defeat = """            if (NPC.homeless && canSayDefeatQuote && Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedDevi"))
            {
                canSayDefeatQuote = false;
                return DeviChat("Defeat");
            }"""
        new_defeat = """            /*
            if (NPC.homeless && canSayDefeatQuote && Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedDevi"))
            {
                canSayDefeatQuote = false;
                return DeviChat("Defeat");
            }
            */"""
        if old_defeat in content:
            content = content.replace(old_defeat, new_defeat)
            modified = True

    if rel_path == os.path.join("NPCs", "Mutant.cs"):
        old_mutant_hp = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                NPC.lifeMax = 77000;
                NPC.defense = 360;
            }"""
        new_mutant_hp = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                NPC.lifeMax = 77000;
                NPC.defense = 360;
            }
            */"""
        if old_mutant_hp in content:
            content = content.replace(old_mutant_hp, new_mutant_hp)
            modified = True

        old_mutant_ai = """                if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
                {
                    NPC.lifeMax = 77000;
                    NPC.life = NPC.lifeMax;
                    NPC.defense = 360;
                }"""
        new_mutant_ai = """                /*
                if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
                {
                    NPC.lifeMax = 77000;
                    NPC.life = NPC.lifeMax;
                    NPC.defense = 360;
                }
                */"""
        if old_mutant_ai in content:
            content = content.replace(old_mutant_ai, new_mutant_ai)
            modified = True

        old_mutant_spawn = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("MutantAlive"))
            {
                return false;
            }"""
        new_mutant_spawn = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("MutantAlive"))
            {
                return false;
            }
            */"""
        if old_mutant_spawn in content:
            content = content.replace(old_mutant_spawn, new_mutant_spawn)
            modified = True

        old_mutant_defeat = """            if (NPC.homeless && canSayDefeatQuote && Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                canSayDefeatQuote = false;

                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("EternityMode"))
                    return MutantChat("EternityDefeat");
                else
                    return MutantChat("Defeat");
            }"""
        new_mutant_defeat = """            /*
            if (NPC.homeless && canSayDefeatQuote && Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                canSayDefeatQuote = false;

                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("EternityMode"))
                    return MutantChat("EternityDefeat");
                else
                    return MutantChat("Defeat");
            }
            */"""
        if old_mutant_defeat in content:
            content = content.replace(old_mutant_defeat, new_mutant_defeat)
            modified = True

        old_mutant_armor = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && Main.rand.NextBool(4))
            {
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("MutantArmor"))
                    return MutantChat("MutantArmor");
            }"""
        new_mutant_armor = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && Main.rand.NextBool(4))
            {
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("MutantArmor"))
                    return MutantChat("MutantArmor");
            }
            */"""
        if old_mutant_armor in content:
            content = content.replace(old_mutant_armor, new_mutant_armor)
            modified = True

        old_mutant_dialogue = """                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
                {
                    dialogue.Add(MutantChat("DefeatCommon"));
                }
                else if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedFishronEX") || (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedAbom"))
                {
                    dialogue.Add(MutantChat("DefeatAbom"));
                }"""
        new_mutant_dialogue = """                /*
                if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
                {
                    dialogue.Add(MutantChat("DefeatCommon"));
                }
                else if ((bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedFishronEX") || (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedAbom"))
                {
                    dialogue.Add(MutantChat("DefeatAbom"));
                }
                */"""
        if old_mutant_dialogue in content:
            content = content.replace(old_mutant_dialogue, new_mutant_dialogue)
            modified = True

        old_shop = """        public override void ModifyActiveShop(string shopName, Item[] items)
        {
            if (!ModLoader.TryGetMod("FargowiltasSouls", out Mod fargoSouls))
            {
                return;
            }

            if (shopName.Replace($"{Mod.Name}/{DisplayName}/", "") is ShopName1 or ShopName2 or ShopName3)
            {
                foreach (var item in items)
                {
                    if (item is null || item.IsAir)
                    {
                        continue;
                    }

                    float modifier = 1f;
                    if ((bool)fargoSouls.Call("MutantDiscountCard"))
                    {
                        modifier -= 0.2f;
                    }

                    if ((bool)fargoSouls.Call("MutantPact"))
                    {
                        modifier -= 0.3f;
                    }

                    item.shopCustomPrice = (int)((item.shopCustomPrice ?? item.GetStoreValue()) * modifier);
                }
            }
        }"""
        new_shop = """        public override void ModifyActiveShop(string shopName, Item[] items)
        {
            // FargowiltasSouls discount card logic commented out for Track B
        }"""
        if old_shop in content:
            content = content.replace(old_shop, new_shop)
            modified = True

        old_atk_str = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                damage = 700;
                knockback = 7f;
            }
            else if (NPC.downedMoonlord)"""
        new_atk_str = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                damage = 700;
                knockback = 7f;
            }
            else
            */
            if (NPC.downedMoonlord)"""
        if old_atk_str in content:
            content = content.replace(old_atk_str, new_atk_str)
            modified = True

        old_atk_proj = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant") && TryFind("FargowiltasSouls", "MutantSpearThrownFriendly", out ModProjectile penetrator))
            {
                projType = penetrator.Type;
            }
            else if (NPC.downedMoonlord)"""
        new_atk_proj = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant") && TryFind("FargowiltasSouls", "MutantSpearThrownFriendly", out ModProjectile penetrator))
            {
                projType = penetrator.Type;
            }
            else
            */
            if (NPC.downedMoonlord)"""
        if old_atk_proj in content:
            content = content.replace(old_atk_proj, new_atk_proj)
            modified = True

        old_atk_spd = """            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                multiplier = 25f;
                randomOffset = 0f;
            }
            else
            {
                multiplier = 12f;
                randomOffset = 2f;
            }"""
        new_atk_spd = """            /*
            if (Fargowiltas.ModLoaded["FargowiltasSouls"] && (bool)ModLoader.GetMod("FargowiltasSouls").Call("DownedMutant"))
            {
                multiplier = 25f;
                randomOffset = 0f;
            }
            else
            */
            {
                multiplier = 12f;
                randomOffset = 2f;
            }"""
        if old_atk_spd in content:
            content = content.replace(old_atk_spd, new_atk_spd)
            modified = True

    if rel_path == os.path.join("UI", "StatSheetUI.cs"):
        content = re.sub(
            r'if\s*\(Fargowiltas\.ModLoaded\["FargowiltasSouls"\]\)\s*AddStat\("SummonCritical",\s*ItemID\.SlimeStaff,\s*\(int\)ModLoader\.GetMod\("FargowiltasSouls"\)\.Call\("GetSummonCrit"\)\);\s*else\s*AddStat\(""\);',
            'AddStat(""); // SummonCritical (Souls Mod)',
            content
        )
        content = re.sub(
            r'if\s*\(Fargowiltas\.ModLoaded\["FargowiltasSouls"\]\)\s*AddStat\("AttackSpeed",\s*ModLoader\.GetMod\("FargowiltasSouls"\)\.Find<ModItem>\("MythrilEnchant"\)\.Type,\s*\(int\)Math\.Round\(\(float\)ModLoader\.GetMod\("FargowiltasSouls"\)\.Call\("GetAttackSpeed"\)\s*\*\s*100\)\);\s*else\s*AddStat\(""\);',
            'AddStat(""); // AttackSpeed (Souls Mod)',
            content
        )
        content = content.replace(
            'if (ModLoader.TryGetMod("FargowiltasSouls", out Mod soulsMod))',
            'if (false) // if (ModLoader.TryGetMod("FargowiltasSouls", out Mod soulsMod))'
        )
        modified = True

    if rel_path == os.path.join("Projectiles", "FargoGlobalProjectile.cs"):
        content = content.replace(
            'if (ModLoader.TryGetMod("CalamityMod", out Mod calamity))',
            'if (false) // if (ModLoader.TryGetMod("CalamityMod", out Mod calamity))'
        )
        content = content.replace(
            'return Fargowiltas.ModLoaded["MagicStorage"] && TileLoader.GetTile(tile.TileType)?.Mod == ModLoader.GetMod("MagicStorage");',
            'return false; // return Fargowiltas.ModLoaded["MagicStorage"] && ...'
        )
        modified = True

    if rel_path == os.path.join("Items", "Tiles", "CrucibleCosmos.cs"):
        content = content.replace(
            'if (ModLoader.TryGetMod("MagicStorage", out Mod magicStorage))',
            'if (false) // if (ModLoader.TryGetMod("MagicStorage", out Mod magicStorage))'
        )
        modified = True

    if rel_path == os.path.join("Items", "Tiles", "FargoGlobalTile.cs"):
        content = content.replace(
            'bool noAlchemistNPC = !(ModLoader.HasMod("AlchemistNPC") || ModLoader.HasMod("AlchemistNPCLite"));',
            'bool noAlchemistNPC = true; // !(ModLoader.HasMod("AlchemistNPC") || ModLoader.HasMod("AlchemistNPCLite"));'
        )
        modified = True

    return content, modified

def step2_clean_sources():
    print("=== Step 2: Cleaning and redirecting source files ===")
    total_processed = 0
    modified_count = 0
    
    for root, dirs, files in os.walk(TARGET_DIR):
        if "bin" in root or "obj" in root:
            continue
        for f in files:
            if f.endswith(".cs"):
                file_path = os.path.join(root, f)
                rel_path = os.path.relpath(file_path, TARGET_DIR)
                
                with open(file_path, "r", encoding="utf-8", errors="ignore") as fp:
                    content = fp.read()
                    
                cleaned, modified = clean_file_content(rel_path, content)
                
                if modified or cleaned != content:
                    with open(file_path, "w", encoding="utf-8", newline="\n") as fp:
                        fp.write(cleaned)
                    modified_count += 1
                total_processed += 1
                
    print(f"Total .cs files processed: {total_processed}, Modified: {modified_count}")
    return total_processed, modified_count

def step3_verify():
    print("=== Step 3: Verifying cleaning results ===")
    remaining_tml_usings = []
    remaining_tml_refs = []
    
    for root, dirs, files in os.walk(TARGET_DIR):
        if "bin" in root or "obj" in root:
            continue
        for f in files:
            if f.endswith(".cs"):
                file_path = os.path.join(root, f)
                rel_path = os.path.relpath(file_path, TARGET_DIR)
                with open(file_path, "r", encoding="utf-8", errors="ignore") as fp:
                    for line_idx, line in enumerate(fp, 1):
                        if re.search(r'^\s*using\s+Terraria\.ModLoader', line):
                            remaining_tml_usings.append(f"{rel_path}:{line_idx}: {line.strip()}")
                        if "Terraria.ModLoader." in line:
                            remaining_tml_refs.append(f"{rel_path}:{line_idx}: {line.strip()}")

    print(f"Remaining 'using Terraria.ModLoader...': {len(remaining_tml_usings)}")
    for r in remaining_tml_usings:
        print(f"  [RESIDUAL USING] {r}")

    print(f"Remaining inline 'Terraria.ModLoader...': {len(remaining_tml_refs)}")
    for r in remaining_tml_refs:
        print(f"  [RESIDUAL REF] {r}")

    # Check png and hjson preservation
    png_count = 0
    hjson_count = 0
    for root, dirs, files in os.walk(TARGET_DIR):
        for f in files:
            if f.endswith(".png"):
                png_count += 1
            elif f.endswith(".hjson"):
                hjson_count += 1
    print(f"Target directory resource counts: {png_count} .png files, {hjson_count} .hjson files")

    return len(remaining_tml_usings) == 0 and len(remaining_tml_refs) == 0, remaining_tml_usings, remaining_tml_refs

if __name__ == "__main__":
    copied = step1_copy_sources()
    total, modified = step2_clean_sources()
    success, usings, refs = step3_verify()
    print(f"\nExecution finished. Success: {success}")
