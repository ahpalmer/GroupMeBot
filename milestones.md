# Milestones

Status: ⬜ not started · 🟨 in progress · ✅ done

## 🟨 Achievements read the conversation in the right order

**Problem:** GroupMe's messages API returns the newest message first, and that list went
straight into the achievement prompt, so Claude read the conversation backwards.

**Fix:** `GroupMeMessageHistory` sorts messages by `created_at`, oldest first, and the
prompt labels the conversation "oldest first". Branch: `fix/achievement-message-order`.

- [x] Sort history oldest-first, with unit tests
- [ ] Merge to `ppe` and check that a PPE achievement references the conversation sensibly
- [ ] Merge to `main`

## ⬜ Read-only Azure access for the dev agent

**Goal:** Give the coding agent (Claude Code on the dev VM) its own Azure CLI identity with
read-only access to the bot's resources, separate from the owner's personal account. The
agent can then check deployments, app settings, logs and blob contents without borrowing
personal credentials and without being able to change anything.

### Identity

Use a dedicated identity, not the owner's account:

- **Preferred: managed identity.** If the dev VM runs in the same Azure tenant, enable its
  system-assigned managed identity and grant the roles below to it. The agent signs in with
  `az login --identity`, and there is no secret to store or rotate.
- **Otherwise: a service principal** (e.g. `groupmebot-agent-reader`) authenticated with a
  certificate, or a client secret with a short expiry. Keep the credential on the VM only
  (outside the repo, file mode `600`), never in GitHub, and set a rotation reminder.

### Access (least privilege)

| Scope | Role | Allows |
|-------|------|--------|
| PPE and prod resource groups | **Reader** | See the Function Apps, storage accounts, Key Vault metadata and App Insights; query logs |
| PPE and prod storage accounts | **Storage Blob Data Reader** | List and read blobs, e.g. check that the `achievement-people` photos are uploaded |
| PPE and prod Function Apps (optional) | Custom role with `Microsoft.Web/sites/config/list/action` | Read app settings. **Decide first:** this exposes setting values, including the storage connection string with its account key. Key Vault references show as references, not secrets |

Explicitly **not** granted: Contributor/Owner, Key Vault secret read, any write or restart.

### Tasks

- [ ] Install the Azure CLI on the dev VM (the owner runs this with sudo; the agent's
      sandbox can't)
- [ ] Create the identity (managed identity or service principal)
- [ ] Assign Reader on the PPE and prod resource groups
- [ ] Assign Storage Blob Data Reader on the PPE and prod storage accounts
- [ ] Decide on app-settings read access; if yes, create and assign the custom role
- [ ] Sign the agent in as that identity on the VM and confirm `az account show`
      reports the identity, not the personal account
- [ ] Record the identity's name, roles and credential expiry (not the secret) here

### Done when

- `az functionapp list -o table` shows `GroupMeBot-PPE` and `GroupMeBot-Prod`
- The agent can query the `AchievementImageWorker` logs in App Insights
- `az storage blob list --auth-mode login ...` lists the `achievement-people` photos
- A write attempt (e.g. `az functionapp restart`) **fails** with an authorization error
- No personal credentials are on the VM

## ⬜ "bot picture" trigger: images on request

**Goal:** When someone sends a message containing the words **"bot"** and **"picture"**, the
bot sends their whole message to OpenAI as the image prompt and posts the result to the chat.
If the message refers to the sender or the group, the bot attaches reference photos so the
people in the picture look like them.

### Behavior

| Message contains | Reference photos sent with the prompt |
|------------------|---------------------------------------|
| "me" (e.g. "bot picture of me as a wizard") | The sender's photo |
| "us" (e.g. "bot picture of us storming a castle") | Everyone's photos (all of `AchievementPhotos:People`) |
| Neither | None, prompt only |

- Match "bot" and "picture" as whole words in any order and any case, the same way the
  existing "bot achievement" and "bot message" triggers work.
- The prompt is the sender's entire message, unchanged.
- Messages from bots are ignored, as they are today.

### Approach

Most of the pieces already exist from the achievement images work:

- **Trigger:** a new regex in `MessageIncoming` that enqueues a picture request and returns
  straight away. Generation takes 10–60 seconds and GroupMe retries slow webhooks, so it
  must go through a queue, like `AchievementImageWorker`.
- **Worker:** a queue-triggered function (or a second message type on the existing queue)
  that loads reference photos from `IPersonPhotoStore`, calls `IAiImageClient`, uploads via
  `IGroupMeImageUploader` and posts the image. OpenAI's edits endpoint accepts up to 16
  reference images, so all four photos fit.
- **Pronoun check:** whole-word, case-insensitive match on "me" and "us".

### Decisions needed

- [ ] **Which words count?** Only "me"/"us", or also "my"/"I" and "we"/"our"? "us" also
      appears in phrases like "the US", so whole-word matching alone won't catch everything.
- [ ] **Both "me" and "us"** in one message: send everyone's photos? (Suggested: yes.)
- [ ] **Named people** ("bot picture of Logan as a pirate"): use Logan's photo? Not in
      the original ask, but a natural follow-up since the name-to-ID map already exists.
- [ ] **Overlapping triggers:** what happens if a message matches "bot picture" and also
      "bot achievement" or "bot message"? Pick a precedence.
- [ ] **Refusals:** OpenAI will refuse some prompts. Post a short "couldn't draw that"
      reply, or stay silent like the achievement images do?
- [ ] **Caption:** GroupMe requires text on every bot post. Echo the request, use a fixed
      caption, or tag the requester?
- [ ] **Cost limits:** each picture is a paid API call. Add a per-user cooldown or daily cap?
- [ ] **Kill switch:** a `Pictures__Enabled` setting like `Achievement__ImagesEnabled`.

### Tasks

- [ ] Settle the decisions above
- [ ] Add the trigger, queue message and worker
- [ ] Unit tests: trigger matching, pronoun → photo selection, prompt passthrough
- [ ] Test in PPE: no pronoun, "me", "us", and a prompt OpenAI refuses
- [ ] Merge to `main`

## ⬜ Random looks for achievement images

**Goal:** Add variety to achievement images. Each time an image is generated, the bot picks
a random "look" for the crawler and tells OpenAI to draw them that way, so the same person
doesn't come out the same every time.

### Looks (starting list)

- Super buff
- Really attractive and suave
- Wearing a sharp suit
- Wearing a clown suit
- Super skinny
- Looking like a nerd
- Terrified

### Approach

- **Pick:** `AchievementImageBot` picks one look at random for each image and adds a line to
  the prompt, e.g. "Draw the crawler as: wearing a clown suit." The likeness instructions
  stay, so the person is still recognizable in the new look.
- **Configurable list:** keep the looks in `appsettings.json` (e.g. `Achievement:Looks`) so
  they can be added or removed with an app setting, without a code change.
- **Logging:** log which look was chosen, so a strange or refused image can be traced
  back to it.
- **Tests:** inject the random source so tests can pin the choice and check that the look
  lands in the prompt.

### Decisions needed

- [ ] **Always or sometimes?** Apply a look to every image, or only some of the time
      (e.g. 50%) so the plain caricature still shows up?
- [ ] **Equal odds?** Pick uniformly, or weight some looks to be rarer?
- [ ] **Avoid repeats?** Skip the look used last time for the same person?
- [ ] **Look vs. achievement:** when the achievement suggests a scene, should the look
      override it or blend with it?
- [ ] **"bot picture" trigger:** should those images get a random look too, or only
      achievements?
- [ ] **Refusals:** some looks may trip OpenAI's moderation more often. Drop any that keep
      getting blocked (the moderation retry from PR #10 helps but won't save every one).

### Tasks

- [ ] Settle the decisions above
- [ ] Add the look list to config and the random pick to the image prompt
- [ ] Unit tests with a fixed random source
- [ ] Test in PPE: trigger several achievements and check the looks vary
- [ ] Merge to `main`

## ⬜ Sean's heartthrob mode

**Goal:** About 1 in 10 times Sean (`7663415`) gets an achievement, his image switches to
"heartthrob mode": the prompt asks for an impossibly handsome, smoldering Hollywood leading
man, and the bot sends a second, more flattering photo of Sean as the reference.

### Behavior

- Only when the achievement is about Sean (GroupMe user `7663415`).
- Roughly 10% of the time; the other 90% use his normal photo and prompt.
- In heartthrob mode:
  - **Prompt:** add a line like "Draw him as an impossibly handsome, smoldering Hollywood
    leading man: chiseled jaw, perfect hair, brooding stare." The likeness instructions stay,
    so it's still recognizably Sean.
  - **Photo:** use Sean's alternate photo, `7663415-heartthrob.jpg`, in the same private
    `achievement-people` container.
- If the alternate photo is missing, fall back to the normal photo, still in heartthrob mode.

### Approach

- **Config-driven, not hard-coded to Sean:** an `Achievement:AlternateLooks` setting with an
  entry per person (user ID, chance, prompt line, photo suffix). Sean is the first entry;
  anyone else can get one later without code changes.
- **Photo store:** `IPersonPhotoStore` gets a way to fetch a named variant
  (`{userId}-{variant}.jpg`). It's cached like the normal photo.
- **Random roll:** happens once per image. If heartthrob mode wins, it replaces the random
  look from the "Random looks" milestone rather than stacking with it.
- **Logging:** log when heartthrob mode fires.

### Decisions needed

- [ ] **Photos to send:** only the heartthrob photo, or both photos? Both may give a better
      likeness; only the alternate gives the most flattering result.
- [ ] **Caption:** keep the normal "🏆 TITLE", or add a nod like "(Sean has entered his
      heartthrob era)"?
- [ ] **Exact odds:** 10%, or adjustable in config (suggested: config, default 10%)?

### Tasks

- [ ] Sean's alternate photo uploaded as `7663415-heartthrob.jpg` (PPE and prod containers)
- [ ] Settle the decisions above
- [ ] Add the config, variant photo lookup and prompt line
- [ ] Unit tests with a fixed random source: non-Sean never triggers, Sean triggers at the
      configured odds, missing alternate photo falls back
- [ ] Test in PPE (temporarily set the chance to 100% to see it right away)
- [ ] Merge to `main`
