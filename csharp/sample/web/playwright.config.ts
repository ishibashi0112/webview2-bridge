import { cavoTests } from "@ishibashi0112/cavo/test";

/** *.test.ts を、仮のデータ（mock）と本物の C#（csharp）の両方に流す */
export default cavoTests({ server: "../Sample.WebHost" });
