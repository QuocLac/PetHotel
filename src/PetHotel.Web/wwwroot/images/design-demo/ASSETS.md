# Design demo photography

Accessed and downloaded: 2026-11-07 (Asia/Saigon). Public stock photography is used as illustrative pet/hospitality imagery for the design demo. These images do not establish that the photographed rooms, clinicians, or services are MyPet's actual property or staff. Use descriptive neutral alt text; avoid claiming endorsements or fictitious customer testimonials.

All seven photographs use the [Pexels License](https://www.pexels.com/license/), which permits free website/app use and modification. Attribution is voluntarily retained here. Do not sell unmodified copies, redistribute as stock, imply endorsement, or use an image as the MyPet trademark. Image files are self-hosted; the interface need not contact a third-party CDN.

| Local file | Public source / photographer | Downloaded dimensions | Suggested context |
|---|---|---:|---|
| dog-suite.jpg | [Dog Laying on the Bed](https://www.pexels.com/photo/dog-laying-on-the-bed-10117807/) — Ron Lach | 1440 × 2160 | Hospitality feature / dog rest |
| cat-rest.jpg | [Cute Cat Sleeping on Bed](https://www.pexels.com/photo/cute-cat-sleeping-on-bed-17243050/) — Anete Lusina | 1440 × 2164 | Cat comfort / quiet rest |
| grooming-care.jpg | [Close-up Photo of Bathing of Dog](https://www.pexels.com/photo/close-up-photo-of-bathing-of-dog-6131165/) — Tima Miroshnichenko | 1440 × 2160 | Grooming / bathing care |
| garden-play.jpg | [Two Dogs Playing in a Field with Grass](https://www.pexels.com/photo/two-dogs-playing-in-a-field-with-grass-28171133/) — Elina Volkova | 1440 × 960 | Play / outdoor activity |
| cat-window.jpg | [Cute Cat Looking in Window with Raindrops](https://www.pexels.com/photo/cute-cat-looking-in-window-with-raindrops-17642995/) — Jose Sousa | 1440 × 1029 | Cat profile / calm detail |
| veterinary-care.jpg | [Dog Getting Checked](https://www.pexels.com/photo/dog-getting-checked-7469216/) — Mikhail Nilov | 1440 × 2160 | Health-related editorial illustration; not MyPet clinical staff |
| pet-lounge.jpg | [Cozy Living Room with Sleeping Dog and Natural Light](https://www.pexels.com/photo/cozy-living-room-with-sleeping-dog-and-natural-light-35822322/) — Lydia Griva | 1440 × 1920 | Warm welcome / relaxed pet environment |

Exact download pattern: https://images.pexels.com/photos/{photo-id}/pexels-photo-{photo-id}.jpeg?auto=compress&cs=tinysrgb&w=1440&q=85

Original photograph pages and the license were inspected directly. Every local JPEG was successfully decoded and dimensions verified. All local files are between 130 KB and 478 KB; total approximately 1.8 MB. No competitor layout or website image bundle was copied.

## Existing original mascot

The reusable MyPet puppy is original procedural/vector work in:

- Views/Shared/Components/MyPet/_PetMascot.cshtml
- wwwroot/js/pet-mascot.js
- wwwroot/css/mypet/pet-mascot.css

It uses self-hosted Three.js geometry rather than a copied character/model. Existing animation includes gaze, blinking, breathing, tail wag and a user-triggered wave. It already supports pause, reduced-motion/Save-Data, offscreen/hidden pause, WebGL fallback and disposal on page exit.

## M7 editorial homepage

The homepage uses the existing licensed pet photographs for editorial service discovery. The earlier optional MP4 montage is retired from the homepage; the offline build tool is retained for historical use, and no video is loaded by the homepage.
