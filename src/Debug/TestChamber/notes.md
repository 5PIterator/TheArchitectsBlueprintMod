Let's structure the chambers as follows:
- Setup: A method that runs additional setup logic such as teleporting the player, setting up chest with items, etc.
- Teardown: A method that runs additional teardown logic such as clearing the chest, teleporting the player back, etc.
- SubjectTiles: A list of tiles that are supposed to hold the subject of the chamber.
- SupportTiles: A list of tiles that are supposed to hold the support of the chamber.
- Origin: the origin top-left corner of the chamber.
- TotalSize: the total size of the chamber.