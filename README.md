# Tentandplank
*Disclaimer: made with opus 5.5*

This is a feature mod separate from Economic Overhaul, for people who don't want the economic change.
I will just copy the readme so i don't need to write twice.

Difference is that Water damage, impact damage and tarp wearing is default off. So you can use tarp and pole just for aesthetic.

## Cargo water damage (CAN BE TOGGLE OFF IN CONFIGURATOR)
<img width="3840" height="2160" alt="207573~1" src="https://github.com/user-attachments/assets/90010956-ad69-4ded-a76f-fd009b3750a5" />

- Most of the cargo will now receive water damage when they are soaked in water, under rain, or drop into sea.
  - Trade goods that is not affect by water damage: 
    - coconuts, gems, iron, gold, copper, tools, sculptures, logs, nails, marble, silver, sulfur, rubber.
  - Water damage from soaking in water will start when cargo soaked 15% of it's height in water
    - This means make cargo stand on narror side will make it less vulnerable to water damage.
- Add water damage hint text for all water vulnerable trade good, when point at it will show current water damage level.
  - It start from 0%, progress to 100%.
  - This hint text can be toggle off in Configurator
- Cargo that receive water damage will receive price penalty. For mission cargo, it also affect reputation.
  - This effect start at 10% water damage, so you have some buffer.
  - Loan principal and interest won't get discount, pay up sucker
- Liquid cargo (All alcohol and water) also receive water damage, but won't get their price reduce until 100% water damage. When at 100% water damage, liquid cargo lose value.
  - You can still drink 100% water damage alcohol and water, you will be fine.
- When water level in ship pass 15% of the cargo height, it will count as soaked and start damaging the cargo.
  - This means smaller cargo is more easily to get damage, also this means you can avoid this by elevated the cargo.
  - Water level over 15% don't increase damage rate. Soaking damage rate is fixed.
- After 10% of water damage, your cargo will start having water stain, that's your visual cue that your cargo start decreasing value.
- Water damage will also deepen your cargo's crate color.
- Wetted cargo can be dried. As long as it's water damage is below 80% (include 80%). It can be dried back up to 20%
  - 20% water damage will result in 90% good price
- Trade good using luxury curve can only be dried up to 50% (60% of good price)
- Normal lantern will dry cargo as it's 70% covered. Big Lantern from Firefly Grotto will dry cargo as 50% covered.
- Cargo that is drying will show yellow outline.
- Liquid cargo cannot be dried. So don't let it reach 100%.
- Drying requires you to place cargo under open sky. Under full open sky and clear weather, every in game day will dry 30% of water damage.
  - If the cargo is covered by something on top of it partially, it will still dry, but slower.
  - Fully covered cargo (either by other cargo, or by the ship structure) will not dry.
  - Cargo that have water touching it but below it's 15% height will also not dry.
- Rain will damage uncovered cargo. Partially covered cargo still get rain damage, but at slower speed.
  - If you are on small ship that don't have many hull structure to provide cover. Put things on top of cargo to cover it also work.
- The speed that cargo get damage is tied to rain intensity. Inside the storm and at the outskirt of storm will have diffent water damage rate.
- Water damage from rain and soaked water will stack.
- Water damage will only count when ship is near you, so you don't need to worry far away cargo on your other ship become wet.
- When cargo is receiving any kind of water damage, it will show blue outline when you look at it.
## Fragile Cargo (CAN BE TOGGLE OFF IN CONFIGURATOR)
<img width="3840" height="2160" alt="20F85B~1" src="https://github.com/user-attachments/assets/880d8be9-2653-4931-a22b-ea287a41f58a" />

- Gem, Marble and Sculpture is consider fragile cargo.
- Fragile cargo will receive damage whenever ship receive impact damage. Normal wearing damage won't affect it.
- Each percent of damage reduce it's value (and rep if it's mission cargo) accordingly. So a 50% damaged cargo is at 50% value and rep reward.
- Damage cargo cannot be repair, and cargo that reach 0 health will lose all it's value, unlike water damaged cargo.
- Tools have chance to be spawn as fragile cargo in cargo mission.
## Wood plank for repairing
<img width="3840" height="2160" alt="205DBB~1" src="https://github.com/user-attachments/assets/8e809c51-4741-406b-9f1d-6606e0cc2859" />

- Wood plank item is added so you have another way to counter the water damage.
- You can aquire wood plank in 2 way
  - Unbundle Lumber trade good, which gives you 128 plank.
  - Buy Wood Plank Bundle from port with Shipyard. After unbundle it gives you 8 plank. All vendor located near shipyard.
- To fix the hull, attach the wood plank at any part of the hull, and start hammering it.
- Each plank need 20s real life time to hammer. If the ship is already caulked with oakum, hammering time reduce by half.
  - A reminder that oakum lose 12% each day, remember to fill it up.
- Plank needed to fix 1% damage is related to shipyard repair fee. 
  - When aquire plank from lumber, it will roughtly be same cost as repairing in shipyard
  - When aquire plank from Wood Plank Bundle, it will be 1.6x the shipyard repair cost.
  - Currently most expansive hull - Jong, need 20 plank to fix 1% damage.
- There is a configurator option to change wood plank to fix 0.5% hull damage, if you don't like price equivelant approach.
- Plank fixing fee is calculated with 1x lumber price, so if lumber become more expensive/cheaper, it will change your repairing fee.
- Plank's price is tied to port's lumber price. So it will be more expansive in GRC, FA and DC.
- If you remove the plank, it's hammering progress will be reset
- If the lumber is wet, you will get less plank, depends on how wet it is.
### Placement mode for plank
- You can press H to change plank into placement mode.
- Under this mode you it will attached one end at where you aimed, scrolling mouse wheel will rotate at the attached point.
- Hold Q/E and scrolling mouse wheel can to other 2 kinds of rotation.
- Under placement mode, you can change size of plank.
  - Press Q/E to change length, O/L to change width, I/K to change the thickness. You can still adjust it's dimension after attached.
- All wall attachtable item can attach to nailed wood plank, including other plank.
- If nailed the item on plank, when you pick up theplank it will stay on it.
- If you didn't nail the item, it will be drop when picked up
- When there is item nailed on the plank, you cannot change it's size.
- Plank will act as table when it comes to placing small items.
- In configurator you can select the texture and color of the plank, press R on plank to change it's color/texture.
### Carpenter work
<img width="3840" height="2160" alt="20A5B7~1" src="https://github.com/user-attachments/assets/950a1e7e-0399-470a-81fc-7922be69f6df" />

- You can use charting tool on plank/pole to draw line on it
- Add new UI when enter charting tool on plank (don't work on map), where you can select drawing mode, angle step, snapping, cut depth
  - Drawing mode: Straight line, Curve, Compass Radius, Free Hand, Ball.
  - Angle step: how much angle you will move when you pan your pen
  - Edge Snapping: Snap at plank/poles edge and drawing line's end
  - Cut Depth: How deep this will cut.
- Aside from normal camera operating in charting kit mode, you can also change the angle you look at plank by holding Q and pan the camera.
- After draw on the plank, exit the charting UI, and you can use Hatchet to cut off the part you just mark.
  - When aiming with Hatchet, the green part is the one will be cut off
  - The part cutting off will just disappeared
## Canvas pack for rain shelter
<img width="1536" height="864" alt="image" src="https://github.com/user-attachments/assets/544e796a-4dce-4e3e-b087-f69c2185ec88" />

- Canvas pack now sold at every vendor that also sell oakum. You also start with one old canvas pack that only last for 2 days.
- When holding the pack, you can aim at ship's fixed surface and line(shroud/stay), or any item you hammered on board, it will show green shadow as tying spot.
- Press R to set the tying spot of the tarp(minimum 3), then press E to make the tarp.
- Order of assigning spot matter, rope will be run through according to your order, this is made so you can make irregular shape.
- If you misclick, drop the pack will reset the spots.
- All tying spots need to be either on land or on ship.
- If you unnailed the item that is tied to tarp, it will drop and goes back to canvas pack.
- To take off the tarp, go to one of the corner and press R. You will get the canvas pack back.
- Tarp will act like full cover, protecting it from rain, but also prevent it from drying. Partial cover/drying work like before.
- Tarp also provide rain water intake reduction like ship superstructure.
- You can reach the maximum 20% reduction when your tarp is same size as Junk canvas cover.
- Multiple tarp share the 20% maximum limit. Tarp underdeck won't provide the reduction.
- Tarp have 10 in game days lifespan, it will become darker overtime, on 10th day, it will be torn and stop provide cover.
  - Taking out the torn tarp won't produce the canvas pack.
  - Tarp in Canvas pack won't progress their lifespan, you can keep it forever
- Tarp you left on other ship will still progress their lifespan, remember to take it down if you want to go sail other ship!
- You can repair tarp by using another canvas pack. Hold the canvas pack, aim at 1 of the corner and press R.
- In configurator you can select color you want(vanilla sail color), press **R** at tarp knot's to change to configurator selected color.
- Each Tarp can be apply color separately 
- Custom Color option offered. You can input the Hexcode in Configurator to make custom color for your tarp.
- If just press R at tarp knot without manually select any color in configurator, it will just cycle to next color with every press.

## Wood pole
<img width="3840" height="2160" alt="20E978~1" src="https://github.com/user-attachments/assets/76e1bdbb-07ce-415f-9337-56bec8d42296" />

- Sold beside canvas pack, as a 4 poles bundle. Also sold at shipyard vendor beside wood plank.
- Press Q/E to increase/decrease pole length. O/L to adjust diameter. It can be attached like lantern hook onto surface, and you can still adjust it's dimension after attached.
- Pole will be attached at where you aim, scrolling mouse wheel will rotate at the attached point. (same like plank)
  - Holding Q while scrolling will rotate left/right instead.
- After nailed, it can be use to attach tarp (don't have to be attaching, just nailed will do)
- Wood pole can support tarp after nailed, so you can make tent/bimini like structure
- If unnailed the pole, the tarp will be drop or become unsupported.
- All wall attachtable item can attach to nailed wood pole, including other wood pole
- If nailed the item on wood pole, when you pick up the wood pole it will stay on the pole.
  - If you didn't nail the item, it will be drop when picked up
  - When there is item nailed on the pole, you cannot change it's length.
- Press H while holding a wood pole to switch to bracing mode, under this mod you can push the ship, fending and punting.
  - To push, just treat the tip of the pole as extension of your hand, still press F to push.
  - To fend, aim the pole at any surface, when it touch something it will automatically fend for you.
    - At 8m long (longest length for a single pole), you can stop a ship running at 6 knots toward the solid things.
  - To punt, aim your pole at sea bed and press F like you push the ship.
- Press P to enter Punting mode, unlike in bracing mode, you can just press Q to punt forwad and E to punt backward. No need to look at the sea bed.
- Under bracing mode, pressing F won't drop the pole, pressing T (throw button) still drop it.
- If you nailed a pole on another pole, the extra length can be used for push/fend/punt also.
- In configurator you can select the texture and color of the pole, press R on pole to change it's color/texture.
## Wood pallet
<img width="3840" height="2160" alt="2088AB~1" src="https://github.com/user-attachments/assets/9037ba22-7def-4f00-ad57-8f220f9446b4" />

- Sold at Shipyard vendor. This is used to level your cargo so it won't get bilge water damage right away.
- Price is tied to plank price, which is tied to lumber price.
- A pallet weight 45 lbs, so there is a trade off if you want to use this.
- After nailed the wood pallet, you can snap the cargo onto the pallet orderly for easier cargo placement.
  - If you didn't nail the pallet, you can still drop cargo on it normally.
- You can put all crate/package on to pallet, aside from huge crate (marble one), barrels, log and lumber.
- You can only snap crate 1 layer high.
- After nailed all the snapped crate on pallet, there will be a rope showing up tied the crates with pallet.
- If you unnail the pallet and pick it up. All the items that is nailed on pallet will be picked up together.
- You can use hatchet to cut pallet in half, it could still take smaller crate.
- Cutting half pallet will give you wood planks.
## Configurator options
- Water damage: toggle on/off. Default off.
- Water damage hint: show when pointing at cargo. Default on
- Water damage speed and Drying speed options.
- Lantern Drying power: default as 70% covered, big lantern -20%
- Cargo Cover ratio: show when pointing at cargo. Default off
- Fragile cargo damage: Toggle on/off. Default off.
- Fragile cargo hint: default on.
- Tarp Wearing: make tarp wear across 10 days. Default off.
- Tarp color: select next color you want to assign, with a custom color option(hexcode needed)
- Blue outline for wet cargo: toggle on/off.
- Yellow outline for drying cargo: toggle on/off
- Plank hammer time: 0s - 20s. Default 20s.
- Plank/pole's weight: select weight per unit (still scale with dimension)
- Plank/pole 's texture and color
- Ignore nailing for snapping cargo on pallet
- Ignore nailing to transport cargo with pallet
