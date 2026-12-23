// Turns the task definition the service uses now into input for
// `aws ecs register-task-definition`, with a new image. Env, secrets, roles,
// size and logging are copied, which is how the current RDS address reaches both
// the API and the migration task. The exception is Seed__*: only the migration
// task gets those, so API tasks never hold the demo admin's password.
//
// The JSON goes to stdout, so messages must go to stderr.
//
// Usage: render-task-definition.mjs <api|migration> <describe-output.json>
// Reads CONTAINER_NAME, IMAGE and, for a migration, MIGRATION_FAMILY.
import { readFileSync } from "node:fs";

const [mode, file] = process.argv.slice(2);
const { CONTAINER_NAME, IMAGE, MIGRATION_FAMILY } = process.env;

function fail(message) {
  console.error(`::error title=Task definition::${message}`);
  process.exit(1);
}

if (!["api", "migration"].includes(mode)) fail(`Unknown mode "${mode}"`);
if (!CONTAINER_NAME || !IMAGE) fail("CONTAINER_NAME and IMAGE must be set");
if (mode === "migration" && !MIGRATION_FAMILY) fail("MIGRATION_FAMILY must be set");

// describe returns these, register rejects them.
const {
  taskDefinitionArn, revision, status, requiresAttributes, compatibilities,
  registeredAt, registeredBy, deregisteredAt,
  ...definition
} = JSON.parse(readFileSync(file, "utf8")).taskDefinition;

const main = definition.containerDefinitions.find((c) => c.name === CONTAINER_NAME);
if (!main) fail(`${taskDefinitionArn} has no container named ${CONTAINER_NAME}`);

const environment = main.environment ?? [];
const names = [...environment, ...(main.secrets ?? [])].map((v) => v.name);
if (!names.includes("ConnectionStrings__Local")) {
  fail(`${taskDefinitionArn} doesn't set ConnectionStrings__Local. The demo stack's task definition must provide it.`);
}

main.image = IMAGE;
// The migration task owns the schema, so API tasks must not migrate on startup.
main.environment = [
  ...environment.filter((v) => v.name !== "Database__MigrateOnStartup"),
  { name: "Database__MigrateOnStartup", value: "false" },
];

if (mode === "api") {
  const notSeed = (v) => !v.name.startsWith("Seed__");
  main.environment = main.environment.filter(notSeed);
  if (main.secrets) main.secrets = main.secrets.filter(notSeed);
}

if (mode === "migration") {
  // Normal after the first deploy: the source is then an API revision made here,
  // without Seed__*, and the admin already exists.
  if (!names.includes("Seed__AdminEmail") || !names.includes("Seed__AdminPassword")) {
    console.error("Seed__AdminEmail or Seed__AdminPassword is not set, so the seed will not create an admin.");
  }

  definition.family = MIGRATION_FAMILY;
  definition.containerDefinitions = [main];
  main.command = ["--migrate", "--seed"]; // arguments to `dotnet Backend.dll`
  main.portMappings = [];
  delete main.healthCheck; // nothing listens, so it would stop the task
}

console.log(JSON.stringify(definition, null, 2));
