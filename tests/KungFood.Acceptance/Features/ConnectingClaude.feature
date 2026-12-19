Feature: Connecting Claude
  A member makes an access token on the account page; an assistant that sends it to the MCP server can list the read-only tools, until the token is revoked.

  Scenario: A token made on the account page opens the MCP server and stops working when it is revoked
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an access token named "Claude Code on my laptop"
    Then the token is shown once with the server address and the Claude Code command
    And asking the MCP server for its tools with the token lists 9 tools
    And asking the MCP server for its tools without a token is refused
    When I revoke the access token "Claude Code on my laptop"
    Then asking the MCP server for its tools with the token is refused

  Scenario: A token made to change the shopping list adds an item that the shopping page then shows
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an access token named "Shopping helper" that can change the shopping list
    Then asking the MCP server for its tools with the token lists 10 tools
    When I ask the MCP server with the token to add "oat milk" to the shopping list
    And I open my shopping list
    Then the shopping list shows "oat milk"

  Scenario: A token made to change the meal plan adds a meal that the plan page then shows
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I make an access token named "Planning helper" that can change the meal plan
    Then asking the MCP server for its tools with the token lists 10 tools
    When I ask the MCP server with the token to plan "Lentil soup" on a Wednesday of next week
    And I open my plan
    And I go to the next week of my plan
    Then "Wednesday" lists the meal "Lentil soup" for everyone

  Scenario: A token made to add and change recipes saves a recipe that the recipe list and the recipe page then show with its assistant source
    Given "Casey Cook" has created an account and is signed in
    When I open my account
    And I make an access token named "Recipe helper" that can add and change recipes
    Then asking the MCP server for its tools with the token lists 11 tools
    When I ask the MCP server with the token to save the recipe "Smoky lentil stew" with the ingredient "2 cups brown lentils, rinsed" and the step "Simmer for 25 minutes."
    And I open my recipes
    Then I see 1 recipe titled "Smoky lentil stew"
    When I open the recipe "Smoky lentil stew"
    Then I see the ingredient "brown lentils" and the step "Simmer for 25 minutes."
    And the recipe says it was saved by an assistant with the token "Recipe helper"

  Scenario: A token made to log what is cooked records a cook with a verdict that the recipe page then shows
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I make an access token named "Cook helper" that can log what I cook
    Then asking the MCP server for its tools with the token lists 10 tools
    When I ask the MCP server with the token to log that I cooked "Lentil soup" today with "Casey Cook" loving it
    And I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe says it was cooked once, today
    And the recipe shows that "Casey Cook" gave the verdict "Loved"
