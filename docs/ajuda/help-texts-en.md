# Help texts (the "?" button)

Generated from `src/LaudoDisco.Core/Ajuda/ajuda.en.json`; to change a text, change the JSON and generate again.

# Rules

## Reallocated sectors

**What it is:** A sector is a tiny piece of the drive where data is stored. When a sector stops working, the drive stops using it and switches to a spare one. This number counts how many times that has happened.

**Why it matters:** A healthy drive usually has zero. Any reallocated sector usually means a higher risk of failure: a study of more than 100,000 drives found that, after the first one, the chance of failing soon rises sharply. With a few reallocated sectors, keep a copy of your important files somewhere else; with many, the drive cannot be trusted.

## Pending sectors

**What it is:** A sector is a tiny piece of the drive where data is stored. This number counts the sectors the drive could not read properly and is keeping under watch. It is like a smudged page in a notebook: the drive waits to see whether the page is still usable or has to be swapped for a spare.

**Why it matters:** A study of more than 100,000 drives found that, after the first sector under watch, the chance of the drive failing soon rises sharply. A healthy drive usually has zero. If any sector is in this state, do not trust the drive with files you cannot afford to lose.

## Uncorrectable sectors

**What it is:** A sector is a tiny piece of the drive where data is stored. This number counts the sectors the drive tried to read or write and could not, even with the corrections it makes on its own. Whatever was stored there may have been lost.

**Why it matters:** A company that tracks many drives lists this number among the five signs most closely linked to failures. A healthy drive usually has zero. With any value above that, do not trust the drive with files you cannot afford to lose.

## Reported uncorrectable errors

**What it is:** This number counts the times the drive could not read a piece of data and reported the error to the computer. In practice, a file may have failed to open or copy. The counter does not normally go down: it keeps a record of what has happened over the drive's life.

**Why it matters:** A company that looks after many drives and publishes its data replaces a drive as soon as this number goes above zero. It notes that drives with zero almost never fail. The program follows the same rule: a single error is enough for the program to recommend not using the drive.

## Command timeouts

**What it is:** The computer gives the drive orders, such as read or write, and waits for the answer. This number counts the times the answer took so long that the computer gave up waiting. The delay can come from the drive, the cable or the adapter.

**Why it matters:** A company that tracks many drives counts this number among those worth looking into once it is above zero. With a USB adapter, use "Safely Remove Hardware" in Windows and try another USB cable or adapter. For an internal drive, ask someone to help check the cable with the computer turned off and unplugged from the wall. Then read the drive again in a few days and see if the number goes up.

## End-to-end errors

**What it is:** Inside the drive, data passes through a fast memory before it reaches the place where it is stored. Along the way, the drive checks that the data is still intact. This number counts the times that check found the data damaged.

**Why it matters:** This is not ordinary wear from use: it usually points to a fault in the drive's electronics. A healthy drive usually has zero. Because this fault can damage files, the program recommends not using the drive from the first occurrence.

## Spin-up retries

**What it is:** A hard drive is the kind with spinning platters, like a very fast record player. When it powers on, the motor has to get the platters spinning. This number counts the times the motor did not manage it on the first try and had to try again.

**Why it matters:** On a healthy drive, this almost never happens. When it does, it usually points to a problem with the motor or the mechanics. That is why the program recommends not using the drive from the first occurrence.

## Essential item below the manufacturer's limit

**What it is:** For each item it tracks, the drive gives a health score and keeps a minimum score chosen by the manufacturer: the manufacturer's limit. The manufacturer marks some items as signs of an approaching failure. This rule checks whether the score of one of these items has reached its limit or dropped below it.

**Why it matters:** It is the manufacturer itself saying that this point has gone past what is acceptable. The technical standard for drives treats this as a warning of approaching failure. Copy anything important and do not use the drive for storing data or for resale.

## Wear item below the manufacturer's limit

**What it is:** For each item it tracks, the drive gives a health score and keeps a minimum score, the manufacturer's limit. Some items measure wear from use, not defects. This rule checks whether the score of one of these items has reached its limit or dropped below it.

**Why it matters:** It usually means wear at that point: the manufacturer does not mark these items as signs of approaching failure. Even so, this point needs attention. Keep a copy of your important files somewhere else.

## Item that was once below the limit

**What it is:** Besides the current health score, the drive keeps the worst score each item has ever had. This rule checks whether any of these worst scores reached the limit, even if the score is fine again today. Temperature items are left out, because heat is already judged by the rule on the highest temperature ever recorded.

**Why it matters:** It is a sign that the drive has already been through a period outside what is acceptable, like a fever that has passed. This needs attention and a copy of your important files. Read the drive again in a few days and see whether the score drops again.

## The drive's own overall health check

**What it is:** The drive checks itself and gives a short answer: either it is fine or it expects to fail. It is like the warning light on a car's dashboard.

**Why it matters:** When the drive itself warns that it is going to fail, the warning is serious: the technical standard for drives created this warning for that purpose. The opposite does not hold, because many drives fail without ever giving this warning. If the warning appeared, copy anything important as soon as possible and do not use the drive for storing data or for resale.

## Media errors (NVMe)

**What it is:** NVMe is a type of drive made only of memory chips, with no spinning parts, usually fitted straight onto the computer's motherboard. This number counts the times the drive found damaged data and could not repair it.

**Why it matters:** Each occurrence means that, at some point, the drive could not deliver a piece of data correctly. A healthy drive usually has zero. For anyone who will store photos and documents, the program recommends not using the drive from the first error.

## Available spare below the limit (NVMe)

**What it is:** NVMe is a type of drive made only of memory chips, with no spinning parts. It keeps a reserve of memory, the available spare, to replace the parts that wear out. The drive reports how much of this reserve is left and what the minimum acceptable level is.

**Why it matters:** Below the minimum the drive itself reports, the reserve is close to running out and the manufacturer considers the drive to be in an alert state. The technical standard for these drives treats this as a serious warning. Copy anything important and do not use the drive for storing data or for resale.

## NVMe critical warning

**What it is:** NVMe is a type of drive made only of memory chips, with no spinning parts. It has a set of serious warnings that switch on by themselves when something goes out of the ordinary. They include the memory reserve below the minimum, reliability being compromised, the drive locked to read-only, and a failure of the protection against power loss.

**Why it matters:** Each of these warnings is the drive itself saying it is not in a normal condition for use. The reason shown for this drive says which warning is on. Copy anything important before doing anything else.

## Drive self-test

**What it is:** The drive itself can run a quick check on itself, the short self-test, which takes a few minutes and erases nothing. The program asks for this check and waits for the result, which the drive gives as passed or failed.

**Why it matters:** When the test fails, the drive has found a fault in itself, and the technical standard for drives records this as a failure. That is why the program recommends not using the drive. If the test was skipped, did not finish, had no confirmed result, or the drive cannot run it, this point is marked as not assessed and does not change the verdict.

## Sections the drive could not read

**What it is:** In the read-only surface scan, the program reads the whole drive, section by section, without writing anything. This number counts the sections the drive could not deliver: they gave an error or got no answer.

**Why it matters:** A section that cannot be read is a place where files may have been lost, or soon will be. A healthy drive reads its whole surface without errors. That is why the program recommends not using the drive from the first such section. If it holds important files, copy them somewhere else as soon as possible.

## Very slow sections when reading

**What it is:** In the read-only surface scan, the program reads the whole drive and measures how long each section takes. This number counts the sections that took many times longer than on a good drive.

**Why it matters:** The delay is usually the drive trying again to read a weak spot, which can turn into a faulty sector. One or two slow sections can be no more than a hiccup in Windows or the adapter, so up to four the program only shows them. From five on, this point needs attention and a copy of your important files.

## The drive stopped responding during the test

**What it is:** During the read-only surface scan, the program asks the drive for one section at a time and waits for the answer. This rule applies when the drive stopped responding altogether and the scan had to stop before the end.

**Why it matters:** It may be a fault in the drive, but it may also be the USB adapter or the cable. That is why the program gives a caution, and the part that was not read is marked as not scanned. With a USB adapter, use "Safely Remove Hardware" in Windows, unplug the USB cable, plug it back in and scan again.

## Defects that went up during the test

**What it is:** The program reads the drive's defect counts before and after the test, such as the sectors swapped for spares and the sectors under watch. This rule applies when any of these counts went up during the test.

**Why it matters:** A defect count that rises within a few hours shows a drive getting worse right now, not an old problem. That is why the program recommends not using the drive. If it holds important files, copy them somewhere else as soon as possible.

## Head parking cycles (2.5")

**What it is:** A hard drive is the kind with spinning platters. The head that reads the data sits over the platters and, when the drive rests, moves back to a stand at the edge: this is called parking. This number counts how many times that has happened, on a 2.5-inch drive, the size used in laptops.

**Why it matters:** Each parking wears the mechanics a little, and manufacturers design these drives for about 600,000 parking cycles. A high number shows a drive that has seen a lot of use, even if it has few power-on hours. Well beyond that limit, the program recommends not using the drive.

## Head parking cycles (3.5" or size not reported)

**What it is:** A hard drive is the kind with spinning platters. The head that reads the data sits over the platters and, when the drive rests, moves back to a stand at the edge: this is called parking. This rule applies to 3.5-inch drives, the size used in desktop computers, and to drives that do not report their size.

**Why it matters:** Each parking wears the mechanics a little, and the mechanics have a usage limit. That limit varies a lot from one model to another, so the program uses the most common value in the manufacturer data sheets we checked. A high number shows a drive that has seen a lot of use; a very high one, a drive that cannot be trusted.

## Power-on hours (hard drive)

**What it is:** A hard drive is the kind with spinning platters. This number counts how many hours the drive has been powered on over its whole life. It is like a car's odometer, which shows how far the car has gone.

**Why it matters:** Over time, the parts that spin and move wear out. Many hours do not mean a fault, but they show a drive that has seen a lot of use, and the chance of failure grows with age. Keep a copy of your important files somewhere else.

## Life used (SSD and NVMe)

**What it is:** SSDs and NVMe drives are made only of memory chips, with no spinning parts. This memory wears a little with every write. The drive itself estimates how much of its expected life has been used: 0% is new, 100% is the end of its expected life.

**Why it matters:** Reaching 100% means the life estimated by the manufacturer is over, not that the drive has stopped. Even so, from that point the program recommends not using it, because the drive has gone past what was expected. From 80%, this point already needs attention and a copy of your important files.

## SSD wear not assessed

**What it is:** An SSD is a drive made only of memory chips, with no spinning parts, and this memory wears out with writing. This version of the program does not measure the wear of SSDs that are not NVMe, like this one.

**Why it matters:** Without knowing the wear, the program cannot honestly say the drive is OK to use without a caution. This does not mean the drive has a problem: it means this point was not assessed. Keep a copy of your important files somewhere else.

## Highest temperature ever recorded

**What it is:** Some drives keep in memory the highest temperature they have ever reached. This number is that memory: the hottest point the drive has recorded in its life, not today's temperature.

**Why it matters:** Heat above what the manufacturer allows for can shorten the life of the parts. Within the expected range, studies see little effect. A high number usually shows that the drive has worked in a hot or poorly ventilated place. Check the airflow where the drive sits.

## Current temperature (hard drive)

**What it is:** A hard drive is the kind with spinning platters. This number is the drive's temperature now, at the moment of the reading. Usually, during the reading the drive is idle or doing little work.

**Why it matters:** A hot drive doing little work usually points to poor airflow, and heat above what the manufacturer allows for can shorten the life of the parts. Within the expected range, studies see little effect. If you were copying files a moment ago, wait a few minutes and read again. If it is still hot, check that air flows around the drive.

## Drive too hot at the moment of the reading

**What it is:** For temperature, the drive gives a score that drops as it gets hotter, and keeps a minimum score chosen by the manufacturer. This rule checks whether, at the moment of the reading, the temperature score was at that minimum or below it. That means the drive was hotter than the manufacturer allows for.

**Why it matters:** Heat of the moment is not a fault: the drive may have been working hard, or be in a place with poor airflow. So the program gives a caution instead of telling you not to use the drive. Wait for the drive to cool down and read again. If the caution stays with the drive cool, check that air flows around it.

## NVMe temperature warning

**What it is:** NVMe is a type of drive made only of memory chips, usually fitted straight onto the computer's motherboard. It switches on a warning by itself when it gets hotter or colder than the limits it reports. The warning shows how the drive is now, not what happened before.

**Why it matters:** Heat above what the manufacturer allows for can shorten the life of the parts. When the drive goes back to a normal temperature, the warning goes off. Check the computer's airflow and read the drive again after it cools down.

## Connection errors (CRC)

**What it is:** Data travels through a cable between the drive and the computer. For each piece that arrives, the drive checks that it came through intact, and CRC is the name of this check. This number counts the times a piece arrived damaged.

**Why it matters:** A study of more than 100,000 drives found these errors usually come from the cable or adapter and say little about the drive's health. The counter does not normally reset. If it rises with a USB adapter, use "Safely Remove Hardware" in Windows and try another cable or adapter. For an internal drive, ask someone to help swap the cable with the computer turned off and unplugged from the wall.

## Connection errors going up now

**What it is:** Data travels through a cable between the drive and the computer, and the drive counts the times a piece arrived damaged. This rule compares that number before and after the test and applies when it went up.

**Why it matters:** Errors that go up now usually mean a cable or adapter with a problem right now, not a fault in the drive. If the drive is in a USB adapter, use "Safely Remove Hardware" in Windows and try another cable or adapter. For an internal drive, ask someone to help swap the cable with the computer turned off and unplugged from the wall. Then test again.

## Shocks recorded

**What it is:** Some drives have a sensor that notices jolts and knocks. This number counts how many times the sensor recorded a strong shock.

**Why it matters:** Each manufacturer counts in its own way, and there is no number that separates normal from dangerous. That is why the program shows this value without judging the drive. It serves as a clue that the drive may have been mishandled.

## Drops detected

**What it is:** Some laptop drives have a sensor that notices when the laptop is falling. At that instant, the drive pulls back the read head to protect the platters. This number counts how many drops the sensor has noticed.

**Why it matters:** A detected drop does not mean the drive hit the floor or that it is faulty. There is no number that separates normal from dangerous, so the program shows the value without judging. A high number is a clue that the laptop took a lot of knocks.

## High fly writes

**What it is:** A hard drive has spinning platters, and the head that writes data passes very close to them without touching. This number counts the times the head was higher than it should be when writing. When that happens, the drive notices and writes again.

**Why it matters:** A vibration or a knock can cause this, and the drive usually corrects itself. There is no number that separates normal from dangerous, and the manufacturer does not publish how to read this value. So the program shows the number for your information, without changing the verdict.

## Unsafe shutdowns (NVMe)

**What it is:** NVMe is a type of drive made only of memory chips, with no spinning parts. This number counts the times it lost power without being warned first, as in a power cut or when the computer is turned off by holding the button. Shutting down from the Windows menu does not count.

**Why it matters:** Almost every used drive has a few, and that is normal. A very high number points to a computer that was often forced off, which raises the chance of a file being left half written. The program shows the number for your information, without changing the verdict.

## Slowdowns due to heat (NVMe)

**What it is:** NVMe is a type of drive made only of memory chips, with no spinning parts. When it gets too hot, it slows down on purpose to cool off. This number counts how many times that has happened.

**Why it matters:** Doing this is a protection, not a fault. A high number shows the drive worked for a long time in a hot place or with poor airflow, and heat above what the manufacturer allows for can shorten the life of the parts. The program shows the number for your information, without changing the verdict.

## Inconsistent reading

**What it is:** Before judging, the program checks that the data it read makes sense together. This rule applies when something impossible shows up, such as data that seems to come from different drives. This usually happens because of the USB adapter. To read again, close anything using the drive, use "Safely Remove Hardware" in Windows, unplug the USB cable from the adapter and plug it back in.

**Why it matters:** With an impossible value, no other data in the reading can be trusted, so the program does not judge the drive. If reading again does not help, turn off the computer, unplug it from the wall and only then connect the drive directly to the motherboard. If you have never done this, ask someone for help; a laptop drive usually has to be taken out and connected to a desktop computer.

## Minimum data to assess

**What it is:** To give a verdict, the program needs the data that weighs most: the sectors swapped for spares, the ones under watch and the manufacturer's limits. On NVMe drives, the essential part is the health log. The drive's own overall health check also counts: in a direct reading, without it the result is "Not enough data". This rule applies when any of this data is missing.

**Why it matters:** Without this data, approving the drive would be guesswork. If the drive is in a USB adapter, use "Safely Remove Hardware" in Windows and try another adapter, or ask someone to help connect the drive to the motherboard with the computer turned off and unplugged from the wall. If the drive is already inside the computer, read it again. If you imported a report, ask for a new, complete one.

# Drive numbers

## Power-on hours

**What it is:** How many hours the drive has been powered on over its whole life. It is like a car's odometer. One year powered on nonstop comes to about 8,760 hours.

**Why it matters:** It shows how much the drive has been used. Many hours are not a fault, but they show a drive that has seen a lot of use. It helps to compare similar drives.

## Power cycles

**What it is:** How many times the drive has been powered on since it left the factory. Each time the drive receives power and starts working, the number goes up by one.

**Why it matters:** On a drive with spinning platters, each start puts strain on the motor and the mechanics. This number alone does not change the verdict. It helps you understand how the drive was used.

## Current temperature

**What it is:** The drive's temperature now, at the moment of the reading. Usually, during the reading the drive is idle or doing little work. If you were copying files a moment ago, wait a few minutes and read again.

**Why it matters:** A hot drive doing little work usually points to poor airflow. Heat above what the manufacturer allows for can shorten the life of the parts. Within the expected range, studies see little effect. Check that air flows around the drive.

## Highest temperature ever recorded

**What it is:** The highest temperature the drive has ever reached and kept in memory. It is the hottest point of its life, not today's temperature. Not every drive keeps this value.

**Why it matters:** Heat above what the manufacturer allows for can shorten the life of the parts. Within the expected range, studies see little effect. A high number usually shows that the drive has worked in a hot or poorly ventilated place. Check the airflow where the drive sits.

## Life used

**What it is:** On drives made only of memory chips, the memory wears a little with every write. The drive estimates how much of its expected life has been used: 0% is new, 100% is the end of its expected life.

**Why it matters:** It shows how much of the estimated life is gone: the closer to 100%, the less of the expected life is left. Reaching 100% does not mean the drive has stopped, but that it has gone past what was expected.

# Verdicts

## OK to use

**What it is:** The program found nothing wrong in what the drive reports about itself. None of the points assessed went past its limit. Some items appear in the list only for information and do not count toward the verdict.

**Why it matters:** The panel footer says whether the read-only surface scan was run: without it, the program read only what the drive reports about itself, not every tiny piece; with it, the program also read the whole drive, section by section. Even so, OK to use is not a guarantee: no program can guarantee that a drive will not fail. Always keep a copy of your important files somewhere else.

## Use with caution

**What it is:** The program found points that need attention, but none that lead it to recommend not using the drive. Each point appears in the list, with its reason.

**Why it matters:** These points need attention: they show wear, mishandling or something that could not be assessed. Some, such as sectors swapped for spares, usually mean a higher risk of failure. Read each reason before deciding, and keep a copy of your important files somewhere else.

## Do not use: not for storing data or for resale

**What it is:** The program found at least one serious sign of a fault, or of wear beyond what is acceptable. The reason appears in the list.

**Why it matters:** A drive like this cannot be trusted for storing data or for resale. If it holds important files, copy them somewhere else as soon as possible. This does not mean the drive will stop today, but that the risk is too high.

## Not enough data

**What it is:** The program could not read enough data to give a verdict. This is not a pass, and it does not mean the drive is bad either. Often the USB adapter does not let all the data through, and the reason in the list says what was missing.

**Why it matters:** If the drive is in a USB adapter, use "Safely Remove Hardware" in Windows and try another adapter, or ask someone to help connect the drive to the motherboard with the computer turned off and unplugged from the wall. If the drive is already inside the computer, read it again. If you imported a report, ask for a new, complete one.
