Lets players skip the server queue, keep their spot after disconnecting, or be turned away when the queue is full. Each feature can be toggled and assigned to the permissions of your choice.

## Features

* **Queue skipping:** players with permission skip the queue.
* **Queue holding:** players with permission skip the queue if they reconnect within a set time after disconnecting.
* **First connect skip:** players skip the queue the first time they join, with optional welcome messages.
* **Queue capacity:** players with permission can't join the queue once it reaches a set size.
* **Auth level bypass:** moderators and/or admins skip the queue and ignore its capacity.

## Permissions

* `ultimatequeue.default` -- By default, holds the player's spot on disconnect, and makes them subject to the queue capacity (if enabled)
* `ultimatequeue.vip` -- By default, skips the queue, and holds the player's spot on disconnect
* `ultimatequeue.firstconnect` -- Granted automatically after a player's first connection to mark them as no longer new. **Don't grant this to a group**, or new players in it won't skip the queue. Revoke it from a player to treat them as new again

No permissions are granted to groups automatically. To apply the default behavior to all players, use `oxide.grant group default ultimatequeue.default`.

The permissions used by each feature can be changed in the configuration. You may use permissions from other plugins, or create your own by adding any name starting with `ultimatequeue.`.

## Configuration

* **Auth Level required to skip queue no matter what** -- Players with this auth level or higher skip the queue and ignore its capacity. `1` = moderators and admins, `2` = admins only, `3` = nobody
* **Enable first connect skip queue?** -- Whether players skip the queue the first time they join. Players who joined before the plugin was installed also count as new
* **Enable Queue Capacity?** -- Whether to limit the size of the queue
* **...they are affected by queue capacity** -- Players with any of these permissions are rejected when the queue is full
* **Queue capacity** -- Number of queued players at which the queue is considered full
* **Enable Queue Holding?** -- Whether players can skip the queue after disconnecting
* **...their queue spot is held on disconnect** -- Players with any of these permissions have their spot held
* **Number of minutes to allow a user to reconnect without a queue** -- How long a spot is held. Held spots are lost if the plugin or server restarts
* **Enable Queue Skipping?** -- Whether players with permission skip the queue
* **...they will skip the queue** -- Players with any of these permissions skip the queue
* **...message the new user** -- Whether to welcome new players in chat. Requires first connect skip
* **...announce it to all users** -- Whether to announce new players to everyone else. Requires first connect skip

### Default configuration

```json
{
  "Auth Level required to skip queue no matter what (3 = none, 2 = admin, 1 = moderator)": 1,
  "Enable first connect skip queue?": true,
  "Enable Queue Capacity?": false,
  "If a player has one of the listed permissions, they are affected by queue capacity.": [
    "ultimatequeue.default"
  ],
  "Queue capacity": 50,
  "Enable Queue Holding?": true,
  "If a player has one of the listed permissions, their queue spot is held on disconnect": [
    "ultimatequeue.default",
    "ultimatequeue.vip"
  ],
  "Number of minutes to allow a user to reconnect without a queue": 5,
  "Enable Queue Skipping?": true,
  "If a player has one of the listed permissions, they will skip the queue": [
    "ultimatequeue.vip"
  ],
  "When a user joins for the first time, message the new user. Only works with first connect queue skip enabled": true,
  "When a user joins for the first time, announce it to all users. Only works with first connect queue skip enabled": true
}
```

## Localization

```json
{
  "CapacityReached": "The server's queue is full.",
  "FirstJoinMessage": "Welcome to the server!",
  "FirstJoinMessageGlobal": "Welcome {0} to the server!"
}
```
