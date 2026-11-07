/**
 * Assembles the Monster Chef research figures into a single Word document, matching
 * the style of the example screenshots: each figure is followed by a numbered caption,
 * then a justified paragraph that introduces and contextualises it for the study.
 *
 * Output: MonsterChef_Research_Figures.docx (same folder).
 */

const fs = require("fs");
const path = require("path");
const {
  Document, Packer, Paragraph, TextRun, ImageRun, HeadingLevel, AlignmentType,
  PageOrientation, BorderStyle, LevelFormat,
} = require("docx");

const ROOT = __dirname;
const out = path.join(ROOT, "MonsterChef_Research_Figures.docx");
const png = (name) => fs.readFileSync(path.join(ROOT, name));

// ── Helpers ─────────────────────────────────────────────────────────
function P(text, opts = {}) {
  return new Paragraph({
    alignment: opts.center ? AlignmentType.CENTER : AlignmentType.JUSTIFIED,
    spacing: { line: 360, after: 200, before: opts.before || 0 },
    indent: opts.indent === false ? undefined : { firstLine: 720 },
    children: [new TextRun({ text, font: "Times New Roman", size: 24, bold: !!opts.bold, italics: !!opts.italics })],
  });
}
function H1(text) {
  return new Paragraph({
    heading: HeadingLevel.HEADING_1,
    alignment: AlignmentType.LEFT,
    spacing: { before: 360, after: 120 },
    children: [new TextRun({ text, font: "Times New Roman", size: 28, bold: true })],
  });
}
function Caption(text) {
  return new Paragraph({
    alignment: AlignmentType.CENTER,
    spacing: { before: 60, after: 240 },
    children: [new TextRun({ text, font: "Times New Roman", size: 24, italics: true })],
  });
}
function Fig(file, w, h) {
  return new Paragraph({
    alignment: AlignmentType.CENTER,
    spacing: { before: 200, after: 60 },
    children: [new ImageRun({
      type: "png",
      data: png(file),
      transformation: { width: w, height: h },
      altText: { title: file, description: file, name: file },
    })],
  });
}

// ── Body ────────────────────────────────────────────────────────────
const blocks = [];

// Document title
blocks.push(new Paragraph({
  alignment: AlignmentType.CENTER,
  spacing: { after: 120 },
  children: [new TextRun({ text: "MONSTER CHEF — System Diagrams (Chapter 3 Figures)",
                          font: "Times New Roman", size: 32, bold: true })],
}));
blocks.push(new Paragraph({
  alignment: AlignmentType.CENTER,
  spacing: { after: 360 },
  children: [new TextRun({ text: "VR Cooking Simulation for Cookery (Grade 11–12)",
                          font: "Times New Roman", size: 24, italics: true })],
}));

// ── Figure 4: Data Flow ─────────────────────────────────────────────
blocks.push(H1("Data Flow Diagram"));
blocks.push(Fig("fig4_data_flow.png", 600, 369));
blocks.push(Caption("Figure 4 Data Flow"));
blocks.push(P(
  "In Figure 4, Understanding the flow of data within a system is important to ensure proper organization, processing, and management of information. Furthermore, Data Business explained that Data Flow Diagrams are essential tools that help organizations understand how data is handled and managed within a system environment (Angelova, 2025). In relation to this study, the Data Flow Diagram helps the researchers organize the movement of data between the Cookery students, teachers, and the Firebase database. The Monster Chef System is composed of two cooperating modules — an Admin Web application built with Next.js, which handles registration, account approval, section management, and live monitoring, and a VR Game built in Unity, where the student actually performs the cooking simulation. Both modules read from and write to the same Firebase backend, ensuring that progress and scores remain consistent across devices."
));

// ── Figure 6: System Flowchart ──────────────────────────────────────
blocks.push(H1("System Flowchart"));
blocks.push(Fig("fig6_flowchart.png", 460, 580));
blocks.push(Caption("Figure 6 System Flowchart"));
blocks.push(P(
  "In Figure 6, A System Flowchart helps researchers better understand and organize the processes involved in developing a system by presenting them in a simple, structured way. In addition, Ghritlahare (2025) said that flowcharts are powerful visual tools that represent actions, decisions, and outcomes to make complex procedures easier to follow. In relation to this study, the System Flowchart maps the entire Monster Chef cooking experience — from launching the application and selecting a recipe, to performing each step (such as cutting, measuring, and stirring), validating correctness, awarding points, and saving the final score to the Firebase database. This helps the researchers identify each interaction the Cookery student will go through during simulation."
));

// ── Figure 7: Use Case ──────────────────────────────────────────────
blocks.push(H1("Use Case Diagram"));
blocks.push(Fig("fig7_use_case.png", 620, 430));
blocks.push(Caption("Figure 7 Use Case Diagram"));
blocks.push(P(
  "In Figure 7, the Use Case Diagram presents the interactions between the Student and the Teacher and the proposed Monster Chef VR Cooking Simulator System. The system has two primary actors: the Student, who registers on the Admin Web, sets a grade level and section, waits for teacher approval, and then logs into the VR Game to select a recipe (Adobo, Sinigang, Kaldereta, Curry), perform cooking simulation, and receive feedback; and the Teacher, who handles all administrative tasks — approving students, managing sections, viewing section scores, monitoring live student streams, reviewing progress, and generating reports. According to Lucidchart (2025), Use Case Diagrams provide a clear view of how different users interact with a system and the functions available to each role. This diagram helps the researchers ensure that all responsibilities of every actor in the Monster Chef system are properly defined and that no required functionality is missed during development."
));

// ── Figure 8: Database Schema ───────────────────────────────────────
blocks.push(H1("Database Schema"));
blocks.push(Fig("fig8_schema.png", 640, 384));
blocks.push(Caption("Figure 8 Database Schema"));
blocks.push(P(
  "In Figure 8, Having a well-structured database is essential in ensuring that information within the system remains accurate, accessible, and properly connected. In addition, Panagea et al. (2025) explains that database structures designed with common formats and organized data pools help improve traceability, reporting, and collaborative analysis of collected information. In relation to this study, the researchers will utilize Firebase Firestore as the primary database. The schema is composed of three main collections: USERS, which stores account information for both students and teachers (including role, grade level, section assignment, approval status, and timestamps); SECTIONS, which represents a class assigned to a specific teacher; and SCORES, which records each cooking attempt with its recipe, score, errors, duration, and star rating. The foreign-key relationships ensure that every score and every student can be linked back to their teacher and section, enabling reliable reporting and performance tracking in Cookery."
));

// ── Figure 9: Database Instance ─────────────────────────────────────
blocks.push(H1("Database Instance"));
blocks.push(Fig("fig9_instance.png", 640, 448));
blocks.push(Caption("Figure 9 Database Instance"));
blocks.push(P(
  "In Figure 9, sample data within the proposed Monster Chef database is presented to demonstrate how the structures designed in the schema actually store real records. These stored records allow the system to effectively monitor student performance, manage simulation activities, and maintain reliable information throughout the learning process. The USERS table holds account-level information for students and teachers — including the unique user ID, email, display name, role, section assignment, and approval status; the SECTIONS table represents the classes managed by each teacher and includes the section name, teacher reference, and total student count; while the SCORES table records each cooking attempt with its recipe, final score, error count, completion time, star rating, and the section and teacher to which the score belongs. Together, these collections form the foundation of the Monster Chef data model and provide the traceability needed for academic evaluation in Cookery."
));

// ── Figure 10: GANTT ────────────────────────────────────────────────
blocks.push(H1("GANTT Chart"));
blocks.push(Fig("fig10_gantt.png", 640, 380));
blocks.push(Caption("Figure 10 GANTT Chart"));
blocks.push(P(
  "In Figure 10, Proper scheduling and task organization are important to ensure that the development process of the proposed system will be completed efficiently and on time. Moreover, Roux (2026) explained that Gantt charts visually present project tasks through timelines and horizontal bars that indicate the duration, starting dates, and completion dates of each activity. In relation to this study, the researchers will utilize the GANTT Chart to monitor the workflow, manage project activities, and track the progress of the proposed Monster Chef VR Cooking Simulator throughout its development. This also helps the researchers improve coordination, maintain proper scheduling, and ensure that each phase of the project is completed according to the planned timeline."
));

// ── Build ───────────────────────────────────────────────────────────
const doc = new Document({
  styles: {
    default: { document: { run: { font: "Times New Roman", size: 24 } } },
    paragraphStyles: [
      { id: "Heading1", name: "Heading 1", basedOn: "Normal", next: "Normal", quickFormat: true,
        run: { size: 28, bold: true, font: "Times New Roman" },
        paragraph: { spacing: { before: 240, after: 120 }, outlineLevel: 0 } },
    ],
  },
  sections: [{
    properties: {
      page: {
        size: { width: 12240, height: 15840 }, // US Letter
        margin: { top: 1440, right: 1440, bottom: 1440, left: 1440 },
      },
    },
    children: blocks,
  }],
});

Packer.toBuffer(doc).then((buffer) => {
  fs.writeFileSync(out, buffer);
  console.log("Wrote", out, "(" + buffer.length + " bytes)");
});
