# SelfTrackler
Hi my name is 'imcrab' and this is the revival of my old mod [Self-Tracker](https://github.com/immcrab/Self-Tracker).

The old one stopped working so I remade it from scratch. It sends messages to your Discord server through a webhook when you play Gorilla Tag.

(old video for the original mod is [here](https://www.youtube.com/watch?v=Yw2vO8smPho))

# What it does
- sends a message when you start Gorilla Tag (only once per session)
- sends a message when you join a lobby, with stuff like:
  - public or private
  - room code
  - players (like 7/10)
  - gamemode, map, queue, region
  - time
  - platform (Steam/Meta)
  - the lobby you were in before
- sends a new message when you switch lobbies
- doesn't spam if you just reconnect to the same lobby
- you can turn off public or private lobby messages
- you can pick exactly what info shows up in the message

# Installation
download `SelfTrackler.dll` and put it in your plugins folder (`Gorilla Tag\BepInEx\plugins`)

you need [BepInEx](https://github.com/BepInEx/BepInEx), easiest way is [Monke mod manager](https://github.com/The-Graze/MonkeModManager)

# Setup
1. in Discord go to your channel settings > Integrations > Webhooks > New Webhook > Copy Webhook URL
2. open Gorilla Tag and press `TAB`
3. hit Paste, then Save
4. hit Test Webhook to make sure it works

your settings save so you only have to do this once.

**dont share your webhook url with anyone**, it stays on your pc in `BepInEx\config\com.selftrackler.gorillatag.cfg` and never gets sent to other players.

# Building
```
dotnet build -c Release -p:DeployToGame=true
```
change the game path with `-p:GamePath="X:\path\to\Gorilla Tag"` if yours isnt on D:

# Credits
made by imcrab
