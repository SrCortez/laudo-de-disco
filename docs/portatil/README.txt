DRIVE VERDICT (Laudo de Disco) - portable folder version

WHAT THE PROGRAM DOES
  It reads what hard drives, SSDs and NVMe drives report about their own health and tells you whether each one
  is worth using, with the reasons in plain words. The program never writes to the drive it is checking: it
  only reads. Nothing is sent to the internet.

HOW TO OPEN IT
  Double-click "LaudoDisco.exe". There is nothing to install.
  Windows asks for administrator permission, because that is the only way to read the drives. Answer Yes.
  Windows may also show "Unknown publisher": that is because the program does not have a digital signature yet.
  If you want to move the program, move THE WHOLE FOLDER, including the "en" folder; do not take only the .exe,
  because it uses the other files in the folder.
  Do not run the program from the drive you are going to test.

LANGUAGE
  The program works in English and in Portuguese. To change the language, use the "Idioma / Language" selector
  at the top of the window. The program then asks whether to reopen now in the new language; if you choose
  later, the change applies the next time you open it.
  Your choice is kept in the file idioma.txt next to the program, so it travels with the folder, unless that
  computer already has a newer choice saved for the program. If the program folder cannot be written to, the
  choice is kept in %LOCALAPPDATA%\LaudoDisco instead.
  Without a saved choice, the program uses Portuguese if Windows is in Portuguese, and English otherwise.
  To go back to that, delete idioma.txt next to the program and also the one in %LOCALAPPDATA%\LaudoDisco,
  if there is one there: as long as one of them exists, the saved choice is used.
  The "en" folder holds the English texts and is part of the program. Without it, the program shows
  everything in Portuguese.

THE FOUR VERDICTS
  OK to use     - nothing wrong was found in what the drive reports about itself (and, if you ran the
                  "Full check", in the reading of its surface).
  With caution  - the program does not recommend throwing it away, but some points need your attention and a
                  copy of your important files; read the reasons.
  Do not use    - the drive shows signs of a fault or wear beyond the limit; do not keep anything important
                  on it.
  No data       - it was not possible to judge the drive; it did not report enough. This is not a pass.
  "OK to use" is NOT a guarantee. Without the "Full check", the surface of the drive is not tested; even with
  it, no program can guarantee that a drive will not fail. For anything important, always keep a copy
  somewhere else.

FULL CHECK
  This is the button that looks at the drive more carefully than the quick reading. In this order, it:
  1. reads what the drive reports about itself;
  2. on SATA drives, asks the drive to run its own short self-test (the test the drive has built in from the
     factory);
  3. reads the whole surface, from start to end, and shows a map of what read well, what read slowly and what
     could not be read;
  4. reads what the drive reports again and compares it with the start, to see whether anything got worse
     during the check.
  Nothing is written to the drive being checked: the program only reads. The self-test is the drive's own
  test and does not change its files.
  How long it takes: it depends on the size and speed of the drive. On a healthy 2 TB hard drive we measured
  about 160 MB per second, which means about three and a half hours just to read the surface. On an SSD it
  takes a few minutes. On a faulty drive it can take much longer, because each section it cannot read costs
  several seconds of waiting. That is why the check stops by itself after 30 sections the drive could not
  read: by then the drive has already failed the check, and going on would only waste hours.
  You can pause and resume the check, or cancel it whenever you want. The check also pauses by itself if the
  drive gets too hot, and goes on when it cools down. The computer does not go to sleep while the check is
  running, but keep it plugged in to the wall outlet, and do not close the laptop lid or take the computer
  away before the check finishes.
  If the check is canceled or stopped before the end, the surface is marked as "partly tested": that is not
  a pass, and the verdict does not become "OK to use" because of a check that did not finish.

WHERE THE READINGS ARE KEPT
  Each reading is saved automatically in Documents\LaudoDisco\capturas, in the Documents folder of the account
  that approved the administrator request (if someone else typed the administrator password, it is their
  folder).
  Warning: these automatic files INCLUDE the serial numbers of the drives.
  To send a reading to someone (or for a sale listing), use the "Save reading" button: it hides the serial
  numbers by default, and the verdict stays the same.
  To look again at a saved reading, or at a CrystalDiskInfo report someone sent you, use the "Open reading or
  report" button.

WHERE THE ERROR LOG IS KEPT
  In log\erros.log, next to the program. If the program folder cannot be written to, the log goes to
  %LOCALAPPDATA%\LaudoDisco\log\erros.log. If something goes wrong, keep this file and show it to whoever is
  helping you.

CARE WHEN HANDLING DRIVES
  Only connect a drive to the motherboard, or take it out, with the computer turned off and unplugged from
  the wall outlet. If you have no experience with this, ask someone who does for help.
  For a drive connected by a USB cable, use "Safely Remove Hardware" in Windows before you pull out the cable.

COMMAND-LINE PROGRAM (optional)
  The same folder has "sonda.exe", for people who prefer the terminal. Open Terminal as administrator and run
  "sonda read --judge" to read the drives and see the verdict for each one. "sonda judge <file>" shows the
  verdict of a reading that was already saved (no administrator needed). Add "--lang en" or "--lang pt" to
  any command to choose the language for that run.
